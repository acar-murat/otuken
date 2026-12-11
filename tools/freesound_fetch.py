"""Fetch a CC0 sound from Freesound into assets/sounds/<name>.ogg.

    python tools/freesound_fetch.py <name> "<search words>" <max_seconds> [--music] [--skip N]

Searches Freesound for Creative Commons 0 sounds (most downloaded first), checks the licence on
the sound's own page, downloads the public high-quality preview, trims it to max_seconds with a
short fade, normalises loudness (mono for effects, stereo for --music) and adds a row to
assets/sounds/README.md. CC0: free for commercial use, no attribution required.
"""
import html
import os
import re
import subprocess
import sys
import urllib.parse
import urllib.request

UA = {"User-Agent": "Mozilla/5.0 (game asset fetch)"}
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "assets", "sounds")


def get(url: str) -> bytes:
    with urllib.request.urlopen(urllib.request.Request(url, headers=UA), timeout=30) as r:
        return r.read()


def main() -> None:
    args = [a for a in sys.argv[1:] if not a.startswith("--")]
    music = "--music" in sys.argv
    skip = 0
    if "--skip" in sys.argv:
        skip = int(sys.argv[sys.argv.index("--skip") + 1])
        args = [a for a in args if a != str(skip)]
    name, query, max_s = args[0], args[1], float(args[2])
    q = urllib.parse.quote_plus(query)
    page = get(f"https://freesound.org/search/?q={q}&f=license:%22Creative+Commons+0%22&s=Downloads+desc").decode("utf-8", "replace")
    seen = []
    for m in re.finditer(r"/people/([^/]+)/sounds/(\d+)/", page):
        if m.group(2) not in [s[1] for s in seen]:
            seen.append((m.group(1), m.group(2)))
    for author, sid in seen[skip:skip + 6]:
        sp = get(f"https://freesound.org/people/{author}/sounds/{sid}/").decode("utf-8", "replace")
        if "creativecommons.org/publicdomain/zero" not in sp:
            continue
        prev = re.search(r"https://cdn\.freesound\.org/previews/\d+/[\d_]+-hq\.(?:ogg|mp3)", sp)
        title = re.search(r"<title>(.*?)</title>", sp, re.S)
        if not prev:
            continue
        raw = os.path.join(OUT, f"_{name}_raw" + os.path.splitext(prev.group(0))[1])
        with open(raw, "wb") as f:
            f.write(get(prev.group(0)))
        dur = float(subprocess.run(["ffprobe", "-v", "error", "-show_entries", "format=duration", "-of", "csv=p=0", raw],
                                   capture_output=True, text=True).stdout.strip() or 0)
        t = min(dur, max_s)
        fade = min(0.4 if not music else 2.0, t * 0.2)
        dst = os.path.join(OUT, f"{name}.ogg")
        af = f"afade=t=out:st={max(0.0, t - fade):.2f}:d={fade:.2f},loudnorm=I={-18 if music else -16}:TP=-1.5"
        subprocess.run(["ffmpeg", "-y", "-v", "error", "-i", raw, "-t", f"{t:.2f}", "-af", af,
                        "-ac", "2" if music else "1", "-ar", "44100", "-c:a", "libvorbis", "-q:a", "5" if music else "4", dst], check=True)
        os.remove(raw)
        t_clean = html.unescape(title.group(1)).split(" by ")[0].replace("Freesound - ", "").strip() if title else sid
        row = f"| {name}.ogg | [{t_clean}](https://freesound.org/s/{sid}/) | {author} | {query} |\n"
        readme = os.path.join(OUT, "README.md")
        txt = open(readme, encoding="utf-8").read()
        txt = re.sub(rf"^\| {re.escape(name)}\.ogg \|.*\n", "", txt, flags=re.M)
        txt = txt.replace("\nLicences were checked", row.rstrip("\n") + "\n\nLicences were checked", 1) if "| " in txt else txt + row
        # keep the new row inside the table: insert before the blank line that ends it
        open(readme, "w", encoding="utf-8").write(txt)
        print(f"{name}: {t_clean} by {author} (freesound {sid}), {dur:.1f}s -> {t:.1f}s")
        return
    print(f"{name}: no CC0 result with a preview for '{query}'")
    sys.exit(1)


if __name__ == "__main__":
    main()
