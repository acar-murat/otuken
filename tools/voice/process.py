#!/usr/bin/env python3
"""Master the raw voice lines with ffmpeg (on PATH) into the game's two masters.

    out/raw/<lang>/<id>.wav  ->  Assets/Otuken/Resources/Audio/Voice/<lang>/<id>.ogg           (clean)
                             ->  Assets/Otuken/Resources/Audio/Voice/<lang>/vintage/<id>.ogg   (vintage)

Clean: silence trimmed at both ends, 70 Hz high-pass, two-pass loudness normalisation to -16 LUFS (true peak
-1.5 dBTP), 48 kHz mono, Ogg Vorbis q5. In-match call-outs, where clarity wins.

Vintage ("Yesilcam" dubbing-era recipe v1): trimmed, mono, band-limited to the optical-track range
(110 Hz - 7.5 kHz), a forward 1.8 kHz presence bump, soft tanh saturation, compression, an optional 18 ms
slap, a faint band-limited pink hiss under the voice, then -18 LUFS. Menus, hero select, lore.
These are starting points to tune by ear per voice.

    python process.py                      # every raw file not yet mastered
    python process.py --hero alp --lang tr --force
    python process.py --only clean         # or vintage
    python process.py --dry                # vintage without the 18 ms slap
"""
import argparse
import glob
import json
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
RAW = os.path.join(HERE, "out", "raw")
DEST = os.path.join(REPO, "Assets", "Otuken", "Resources", "Audio", "Voice")

TRIM = ("silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.03,"
        "areverse,silenceremove=start_periods=1:start_threshold=-50dB:start_silence=0.06,areverse")
CLEAN_PRE = "aformat=channel_layouts=mono," + TRIM + ",highpass=f=70"
CLEAN_LUFS, CLEAN_TP, CLEAN_LRA = -16.0, -1.5, 11.0

VINTAGE_VOICE = ("aformat=channel_layouts=mono," + TRIM + ",aresample=48000,"
                 "highpass=f=110,lowpass=f=7500,"
                 "equalizer=f=1800:t=q:w=1:g=3,equalizer=f=300:t=q:w=1:g=-2,"
                 "asoftclip=type=tanh,"
                 "acompressor=threshold=0.08:ratio=4:attack=3:release=60:makeup=3")
SLAP = ",aecho=0.9:0.3:18:0.15"
HISS = "anoisesrc=color=pink:amplitude=0.004:sample_rate=48000:duration=60,highpass=f=800,lowpass=f=6000"
VINTAGE_LUFS, VINTAGE_TP, VINTAGE_LRA = -18.0, -1.5, 6.0

OGG = ["-ar", "48000", "-ac", "1", "-c:a", "libvorbis", "-q:a", "5"]


def ffmpeg():
    exe = shutil.which("ffmpeg")
    if not exe:
        sys.exit("ffmpeg not found on PATH")
    return exe


def run(cmd):
    p = subprocess.run(cmd, capture_output=True, text=True, encoding="utf-8", errors="replace")
    if p.returncode:
        sys.exit("ffmpeg failed (%d):\n%s\n%s" % (p.returncode, " ".join(cmd), p.stderr[-2000:]))
    return p.stderr


def measure(exe, src, graph, lufs, tp, lra):
    """First loudnorm pass: returns the measured values for the linear second pass."""
    if ";" in graph or "[" in graph:
        fc = graph + ",loudnorm=I=%s:TP=%s:LRA=%s:print_format=json[o]" % (lufs, tp, lra)
        err = run([exe, "-hide_banner", "-nostats", "-i", src, "-filter_complex", fc, "-map", "[o]", "-f", "null", "-"])
    else:
        af = graph + ",loudnorm=I=%s:TP=%s:LRA=%s:print_format=json" % (lufs, tp, lra)
        err = run([exe, "-hide_banner", "-nostats", "-i", src, "-af", af, "-f", "null", "-"])
    m = re.search(r"\{[^{}]*\"input_i\"[^{}]*\}", err, re.S)
    if not m:
        return None
    return json.loads(m.group(0))


def loudnorm(lufs, tp, lra, meas):
    base = "loudnorm=I=%s:TP=%s:LRA=%s" % (lufs, tp, lra)
    # -inf (a silent file) cannot be used for the linear pass; fall back to the dynamic single pass
    if not meas or any("inf" in str(meas.get(k, "")) for k in ("input_i", "input_tp", "input_lra", "input_thresh")):
        return base
    return base + (":measured_I=%s:measured_TP=%s:measured_LRA=%s:measured_thresh=%s:offset=%s:linear=true"
                   % (meas["input_i"], meas["input_tp"], meas["input_lra"], meas["input_thresh"], meas["target_offset"]))


def clean(exe, src, dst):
    meas = measure(exe, src, CLEAN_PRE, CLEAN_LUFS, CLEAN_TP, CLEAN_LRA)
    af = CLEAN_PRE + "," + loudnorm(CLEAN_LUFS, CLEAN_TP, CLEAN_LRA, meas) + ",aresample=48000"
    run([exe, "-hide_banner", "-nostats", "-y", "-i", src, "-af", af] + OGG + [dst])


def vintage(exe, src, dst, slap=True):
    graph = ("[0:a]" + VINTAGE_VOICE + (SLAP if slap else "") + "[v];" + HISS + "[n];"
             "[v][n]amix=inputs=2:duration=first:weights=1 1:normalize=0")
    meas = measure(exe, src, graph, VINTAGE_LUFS, VINTAGE_TP, VINTAGE_LRA)
    fc = graph + "," + loudnorm(VINTAGE_LUFS, VINTAGE_TP, VINTAGE_LRA, meas) + ",aresample=48000[o]"
    run([exe, "-hide_banner", "-nostats", "-y", "-i", src, "-filter_complex", fc, "-map", "[o]"] + OGG + [dst])


def main():
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8", errors="replace")   # Windows consoles default to cp1252
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("--hero", action="append", help="only ids starting with this hero key (repeatable)")
    ap.add_argument("--lang", action="append", choices=["tr", "en"])
    ap.add_argument("--only", choices=["clean", "vintage"])
    ap.add_argument("--force", action="store_true", help="re-master files that already exist")
    ap.add_argument("--dry", action="store_true", help="vintage without the 18 ms slap echo")
    ap.add_argument("--raw", default=RAW, help="input folder with <lang>/<id>.wav (default out/raw)")
    ap.add_argument("--dest", default=DEST, help="output folder (default Assets/Otuken/Resources/Audio/Voice)")
    a = ap.parse_args()

    exe = ffmpeg()
    langs = a.lang or ["tr", "en"]
    done = skipped = 0
    for lang in langs:
        for src in sorted(glob.glob(os.path.join(a.raw, lang, "*.wav"))):
            lid = os.path.splitext(os.path.basename(src))[0]
            if a.hero and not any(lid.startswith(h + "_") for h in a.hero):
                continue
            targets = []
            if a.only != "vintage":
                targets.append(("clean", os.path.join(a.dest, lang, lid + ".ogg")))
            if a.only != "clean":
                targets.append(("vintage", os.path.join(a.dest, lang, "vintage", lid + ".ogg")))
            for kind, dst in targets:
                if os.path.exists(dst) and not a.force:
                    skipped += 1
                    continue
                os.makedirs(os.path.dirname(dst), exist_ok=True)
                if kind == "clean":
                    clean(exe, src, dst)
                else:
                    vintage(exe, src, dst, slap=not a.dry)
                done += 1
                print("%s %s/%s" % (kind, lang, lid))
    print("mastered %d, skipped %d existing" % (done, skipped))


if __name__ == "__main__":
    main()
