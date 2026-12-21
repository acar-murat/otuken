#!/usr/bin/env python3
"""Render the hero voice lines with Azure Neural TTS (REST API, standard library only).

Reads lines.csv and voices.json next to this file and writes one raw 48 kHz 16-bit mono WAV per line to
out/raw/<lang>/<id>.wav. Files that already exist are skipped, so a run can be stopped and resumed.

    AZURE_SPEECH_KEY     your Speech resource key (never printed, logged or written)
    AZURE_SPEECH_REGION  its region, for example westeurope

    python generate.py --dry-run                 # what would be sent, character count, first SSML
    python generate.py --hero alp --lang tr      # prints the cost and stops
    python generate.py --hero alp --lang tr --yes

The free F0 tier allows 0.5 million characters a month and 20 requests a minute. The script waits between
requests, keeps a per-month character ledger in out/usage.json and refuses to start a run that would take the
month past --budget (default 450000, a safety margin under the free limit).
"""
import argparse
import csv
import datetime
import json
import os
import re
import sys
import time
import urllib.error
import urllib.request
from xml.sax.saxutils import escape, quoteattr

HERE = os.path.dirname(os.path.abspath(__file__))
OUT_RAW = os.path.join(HERE, "out", "raw")
USAGE = os.path.join(HERE, "out", "usage.json")
LOCALE = {"tr": "tr-TR", "en": "en-US"}
OUTPUT_FORMAT = "riff-48khz-16bit-mono-pcm"
FREE_TIER = 500_000
MIN_INTERVAL = 3.2          # seconds between requests: 20 per minute on F0, with margin
MAX_RETRIES = 5


def load_lines(path):
    with open(path, encoding="utf-8", newline="") as f:
        return list(csv.DictReader(f))


def pct(value):
    """'+6%' / '-12%' / '' -> int percent."""
    m = re.fullmatch(r"\s*([+-]?\d+(?:\.\d+)?)\s*%?\s*", value or "0")
    if not m:
        raise ValueError("bad prosody value %r (use +N%% or -N%%)" % value)
    return float(m.group(1))


def fmt(p):
    return "%+d%%" % round(p)


def build_ssml(text, lang, voice, prosody, style, voices):
    """One <speak> document: voice, optional express-as style, and prosody for rate/pitch/volume."""
    locale = LOCALE[lang]
    attrs = " ".join("%s=%s" % (k, quoteattr(v)) for k, v in prosody.items() if v is not None)
    body = "<prosody %s>%s</prosody>" % (attrs, escape(text)) if attrs else escape(text)
    supported = voices.get("base_voices", {}).get(voice, {}).get("styles", [])
    if style and style in supported:
        body = '<mstts:express-as style=%s styledegree="1.3">%s</mstts:express-as>' % (quoteattr(style), body)
    return ('<speak version="1.0" xmlns="http://www.w3.org/2001/10/synthesis" '
            'xmlns:mstts="https://www.w3.org/2001/mstts" xml:lang="%s"><voice name=%s>%s</voice></speak>'
            % (locale, quoteattr(voice), body))


def plan(lines, voices, heroes, langs):
    """[(lang, id, text, ssml, out_path)] for every selected line, existing files included."""
    jobs = []
    cats = voices.get("categories", {})
    for row in lines:
        if heroes and row["hero"] not in heroes:
            continue
        hv = voices["heroes"].get(row["hero"])
        if hv is None:
            sys.exit("voices.json has no entry for hero %r" % row["hero"])
        for lang in langs:
            text = (row.get(lang) or "").strip()
            if not text:
                continue
            v = hv[lang]
            c = cats.get(row["category"], {})
            prosody = {
                "rate": fmt(pct(v.get("rate")) + pct(c.get("rate"))),
                "pitch": fmt(pct(v.get("pitch")) + pct(c.get("pitch"))),
                "volume": fmt(pct(v.get("volume")) + pct(c.get("volume"))) if (v.get("volume") or c.get("volume")) else None,
            }
            ssml = build_ssml(text, lang, v["voice"], prosody, (row.get("azure_style") or "").strip(), voices)
            out = os.path.join(OUT_RAW, lang, row["id"] + ".wav")
            jobs.append((lang, row["id"], text, ssml, out))
    return jobs


def read_usage():
    try:
        with open(USAGE, encoding="utf-8") as f:
            return json.load(f)
    except (OSError, ValueError):
        return {}


def add_usage(chars):
    month = datetime.date.today().strftime("%Y-%m")
    usage = read_usage()
    usage[month] = usage.get(month, 0) + chars
    os.makedirs(os.path.dirname(USAGE), exist_ok=True)
    with open(USAGE, "w", encoding="utf-8") as f:
        json.dump(usage, f, indent=1, sort_keys=True)


def month_usage():
    return read_usage().get(datetime.date.today().strftime("%Y-%m"), 0)


def synthesize(ssml, key, region):
    url = "https://%s.tts.speech.microsoft.com/cognitiveservices/v1" % region
    req = urllib.request.Request(url, data=ssml.encode("utf-8"), method="POST", headers={
        "Ocp-Apim-Subscription-Key": key,
        "Content-Type": "application/ssml+xml",
        "X-Microsoft-OutputFormat": OUTPUT_FORMAT,
        "User-Agent": "otuken-voice-tools",
    })
    for attempt in range(MAX_RETRIES):
        try:
            with urllib.request.urlopen(req, timeout=60) as r:
                return r.read()
        except urllib.error.HTTPError as e:
            if e.code in (429, 500, 502, 503, 504) and attempt < MAX_RETRIES - 1:
                wait = float(e.headers.get("Retry-After") or (5 * 2 ** attempt))
                print("  HTTP %d, waiting %.0f s" % (e.code, wait))
                time.sleep(wait)
                continue
            detail = e.read(300).decode("utf-8", "replace")
            raise SystemExit("Azure returned HTTP %d %s %s" % (e.code, e.reason, detail.strip()))
        except urllib.error.URLError as e:
            if attempt < MAX_RETRIES - 1:
                time.sleep(5 * 2 ** attempt)
                continue
            raise SystemExit("cannot reach Azure: %s" % e.reason)


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")   # Windows consoles default to cp1252
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--hero", action="append", help="only this hero key (repeatable), e.g. alp")
    ap.add_argument("--lang", action="append", choices=sorted(LOCALE), help="only this language (repeatable)")
    ap.add_argument("--dry-run", action="store_true", help="show the plan and one SSML document, send nothing")
    ap.add_argument("--yes", action="store_true", help="confirm the character count and send the requests")
    ap.add_argument("--budget", type=int, default=450_000, help="monthly character cap for this tool (default 450000)")
    ap.add_argument("--lines", default=os.path.join(HERE, "lines.csv"))
    ap.add_argument("--voices", default=os.path.join(HERE, "voices.json"))
    a = ap.parse_args()

    lines = load_lines(a.lines)
    with open(a.voices, encoding="utf-8") as f:
        voices = json.load(f)
    langs = a.lang or ["tr", "en"]
    heroes = set(a.hero or [])
    unknown = heroes - set(voices["heroes"])
    if unknown:
        sys.exit("unknown hero key(s): %s" % ", ".join(sorted(unknown)))

    jobs = plan(lines, voices, heroes, langs)
    todo = [j for j in jobs if not os.path.exists(j[4])]
    chars = sum(len(j[2]) for j in todo)
    ssml_chars = sum(len(j[3]) for j in todo)
    used = month_usage()
    print("lines selected: %d, already rendered: %d, to render: %d" % (len(jobs), len(jobs) - len(todo), len(todo)))
    for lang in langs:
        part = [j for j in todo if j[0] == lang]
        print("  %s: %d lines, %d characters" % (lang, len(part), sum(len(j[2]) for j in part)))
    print("characters to send: %d spoken text (%d with SSML markup)" % (chars, ssml_chars))
    print("this month so far (ledger): %d of %d budget, free tier %d" % (used, a.budget, FREE_TIER))
    if todo:
        print("estimated time: %.0f min at %.1f s per request" % (len(todo) * MIN_INTERVAL / 60, MIN_INTERVAL))

    if a.dry_run:
        if todo:
            print("\nfirst request (%s/%s):\n%s" % (todo[0][0], todo[0][1], todo[0][3]))
        return
    if not todo:
        print("nothing to do")
        return
    if used + chars > a.budget:
        sys.exit("refusing: this run would take the month to %d characters, over the %d budget" % (used + chars, a.budget))
    if not a.yes:
        print("\nnot sent. Re-run with --yes to confirm.")
        return

    key = os.environ.get("AZURE_SPEECH_KEY", "").strip()
    region = os.environ.get("AZURE_SPEECH_REGION", "").strip()
    missing = [n for n, v in (("AZURE_SPEECH_KEY", key), ("AZURE_SPEECH_REGION", region)) if not v]
    if missing:
        sys.exit("missing environment variable(s): %s (see tools/voice/README.md)" % ", ".join(missing))
    if not re.fullmatch(r"[a-z0-9]+", region):
        sys.exit("AZURE_SPEECH_REGION should look like westeurope or eastus")

    last = 0.0
    for n, (lang, lid, text, ssml, out) in enumerate(todo, 1):
        wait = MIN_INTERVAL - (time.monotonic() - last)
        if wait > 0:
            time.sleep(wait)
        last = time.monotonic()
        audio = synthesize(ssml, key, region)
        if not audio or audio[:4] != b"RIFF":
            sys.exit("unexpected response for %s/%s (not a WAV file)" % (lang, lid))
        os.makedirs(os.path.dirname(out), exist_ok=True)
        tmp = out + ".part"
        with open(tmp, "wb") as f:
            f.write(audio)
        os.replace(tmp, out)
        add_usage(len(text))
        print("[%d/%d] %s/%s.wav (%d chars)" % (n, len(todo), lang, lid, len(text)))
    print("done; this month: %d characters" % month_usage())


if __name__ == "__main__":
    main()
