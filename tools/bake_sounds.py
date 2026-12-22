"""Bake every sound the game plays into SourceAssets/Sounds as 16-bit mono WAV (docs/SPEC.md 14.2-14.3).

- The 27 CC0 Freesound clips come from the Godot branch's assets/sounds/*.ogg (credits in THIRD_PARTY.md),
  converted with ffmpeg.
- The synthesised clips (tick, headshot, swallow, spit) follow SPEC 14.2.1: an exponential frequency sweep,
  envelope (1 - t)^2 with a 100-sample attack, 22,050 Hz.
- The footsteps follow SPEC 14.3: 4 gait classes x 5 seeded variants (seed 2207).

Run from the repo root:  python tools/bake_sounds.py [path to the Godot assets/sounds folder]
Then import them in the editor:  tools/import_sounds.py
"""
import math
import os
import random
import shutil
import subprocess
import sys
import wave

import numpy as np

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "SourceAssets", "Sounds")
GODOT_SOUNDS = os.path.join(os.path.dirname(ROOT), "otuken-godot", "assets", "sounds")
RATE = 22050

FILES = [
    "arrowhit", "boom", "bow", "dash", "death", "fire", "gong", "heal", "hit", "horn", "howl", "hurt", "jump",
    "kill", "lose", "menu_music", "orb", "respawn", "shield", "skill", "sparkle", "strike", "swing", "ui_click",
    "ult", "win", "wind",
]

# name: (f0, f1, seconds, wave, volume)  (Godot scripts/sfx.gd _make)
SYNTH = {
    "tick": (2300, 1900, 0.035, "sine", 0.3),
    "headshot_tone": (1760, 1660, 0.16, "sine", 0.45),
    "swallow": (240, 55, 0.38, "sine", 0.7),
    "spit": (80, 320, 0.22, "saw", 0.45),
}

# class: thump Hz, thump, grit, bright, length s, jingle, low weight  (SPEC 14.3)
STEPS = {
    "light": (130.0, 0.12, 0.34, 0.45, 0.08, 0.0, 0.0),
    "medium": (95.0, 0.3, 0.3, 0.3, 0.11, 0.0, 0.05),
    "armored": (90.0, 0.3, 0.28, 0.3, 0.12, 0.09, 0.05),
    "heavy": (52.0, 0.75, 0.24, 0.14, 0.24, 0.0, 0.3),
}
STEP_VARIANTS = 5


def write_wav(name, samples, rate=RATE):
    data = (np.clip(samples, -1.0, 1.0) * 32767.0).astype("<i2")
    with wave.open(os.path.join(OUT, name + ".wav"), "wb") as w:
        w.setnchannels(1)
        w.setsampwidth(2)
        w.setframerate(rate)
        w.writeframes(data.tobytes())


def synth(f0, f1, dur, wave_kind, vol):
    n = max(1, int(RATE * dur))
    i = np.arange(n)
    t = i / n
    f = f0 * np.power(f1 / f0, t)
    p = np.cumsum(f / RATE)
    p -= np.floor(p)
    if wave_kind == "sine":
        x = np.sin(p * 2 * math.pi)
    elif wave_kind == "triangle":
        x = 1.0 - 4.0 * np.abs(p - 0.5)
    elif wave_kind == "square":
        x = np.where(p < 0.5, 1.0, -1.0)
    else:
        x = 2.0 * p - 1.0
    env = (1.0 - t) ** 2 * np.minimum(1.0, i / 100.0)
    return x * env * vol


def step(k, rng):
    f = k[0] * rng.uniform(0.9, 1.1)
    dur = k[4] * rng.uniform(0.9, 1.15)
    n = int(RATE * (dur + 0.06))
    toe = rng.uniform(0.018, 0.03)
    bright = k[3] * rng.uniform(0.85, 1.15)
    bells = [rng.uniform(2700, 3000), rng.uniform(3500, 3900), rng.uniform(4300, 4700)]
    out = np.zeros(n)
    lp = 0.0
    ph = 0.0
    for i in range(n):
        t = i / RATE
        att = min(1.0, t / 0.002)
        ph += f * (1.0 - 0.35 * min(1.0, t / dur)) / RATE
        thump = math.sin(ph * 2 * math.pi) * math.exp(-t / (dur * 0.3)) * k[1]
        lp += bright * (rng.uniform(-1.0, 1.0) - lp)
        heel = math.exp(-t / (dur * 0.22))
        toe_env = (math.exp(-max(0.0, t - toe) / (dur * 0.3)) * 0.7) if t >= toe else 0.0
        grit = lp * (heel + toe_env) * k[2] * 2.2
        jingle = 0.0
        if k[5] > 0.0 and t > 0.008:
            for b in bells:
                jingle += math.sin(t * b * 2 * math.pi) * math.exp(-(t - 0.008) / 0.07)
            jingle *= k[5] / 3.0
        weight = math.sin(t * 150.0 * 2 * math.pi) * math.exp(-t / (dur * 0.25)) * k[6]
        out[i] = (thump + grit + jingle + weight) * att
    return out


def main():
    src = sys.argv[1] if len(sys.argv) > 1 else GODOT_SOUNDS
    os.makedirs(OUT, exist_ok=True)
    ffmpeg = shutil.which("ffmpeg")
    if not ffmpeg:
        sys.exit("ffmpeg is needed to convert the Ogg clips")
    for name in FILES:
        ogg = os.path.join(src, name + ".ogg")
        if not os.path.exists(ogg):
            sys.exit("missing " + ogg)
        subprocess.run([ffmpeg, "-y", "-loglevel", "error", "-i", ogg, "-ac", "1", "-ar", "44100", "-sample_fmt", "s16",
                        os.path.join(OUT, name + ".wav")], check=True)
    for name, (f0, f1, dur, wk, vol) in SYNTH.items():
        if name != "headshot_tone":
            write_wav(name, synth(f0, f1, dur, wk, vol))
    # headshot = its tone with the tick laid over the start (Godot _mix2)
    hs = synth(*SYNTH["headshot_tone"])
    tick = synth(*SYNTH["tick"])
    hs[: len(tick)] += tick
    write_wav("headshot", hs)
    rng = random.Random(2207)
    for kind, k in STEPS.items():
        for v in range(STEP_VARIANTS):
            write_wav("step_%s_%d" % (kind, v), step(k, rng))
    print("baked %d files into %s" % (len(os.listdir(OUT)), OUT))


if __name__ == "__main__":
    main()
