"""Bake the effect textures into SourceAssets/Fx (docs/SPEC.md 15.1). All are our own, made here, CC0.

- T_FxSoft: 64x64 soft sprite, radial alpha 1 -> 0.55 at 0.35 -> 0 (Godot vfx.gd).
- T_FxRing: 256x256 annulus for rings and shockwaves: a bright rim, a faint fill, broken by noise.
- T_FxSmoke: 64x64 soft puff with a little noise, for alpha-blended smoke.

White RGB; the shape is in the alpha channel. Run:  python tools/bake_fx.py
"""
import os

import numpy as np
from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
OUT = os.path.join(ROOT, "SourceAssets", "Fx")


def radius(n):
    c = (np.arange(n) + 0.5) / n * 2.0 - 1.0
    x, y = np.meshgrid(c, c)
    return np.sqrt(x * x + y * y)


def save(name, alpha):
    a = (np.clip(alpha, 0.0, 1.0) * 255.0 + 0.5).astype(np.uint8)
    rgba = np.dstack([np.full_like(a, 255)] * 3 + [a])
    Image.fromarray(rgba, "RGBA").save(os.path.join(OUT, name + ".png"))


def value_noise(n, cells, seed):
    rng = np.random.default_rng(seed)
    g = rng.random((cells + 1, cells + 1))
    g[-1, :] = g[0, :]
    g[:, -1] = g[:, 0]
    t = np.arange(n) / n * cells
    i = t.astype(int)
    f = t - i
    f = f * f * (3 - 2 * f)
    a = g[np.ix_(i, i)]
    b = g[np.ix_(i, i + 1)]
    c = g[np.ix_(i + 1, i)]
    d = g[np.ix_(i + 1, i + 1)]
    fx = f[None, :]
    fy = f[:, None]
    return (a * (1 - fx) + b * fx) * (1 - fy) + (c * (1 - fx) + d * fx) * fy


def main():
    os.makedirs(OUT, exist_ok=True)
    r = radius(64)
    soft = np.where(r < 0.35, 1.0 - (r / 0.35) * 0.45, 0.55 * np.clip(1.0 - (r - 0.35) / 0.65, 0.0, 1.0))
    save("T_FxSoft", soft)

    r = radius(256)
    rim = np.exp(-((r - 0.9) / 0.045) ** 2)
    fill = np.where(r < 0.9, 0.12 * (r / 0.9) ** 2, 0.0)
    noise = value_noise(256, 12, 31) * 0.6 + value_noise(256, 29, 47) * 0.4
    erosion = np.clip((noise - 0.22) / 0.2, 0.0, 1.0)
    save("T_FxRing", (rim * erosion + fill) * (r < 1.0))

    r = radius(64)
    puff = np.clip(1.0 - r, 0.0, 1.0) ** 1.6
    n = value_noise(64, 6, 5) * 0.5 + value_noise(64, 13, 9) * 0.5
    save("T_FxSmoke", puff * (0.55 + 0.45 * n))
    print("baked into " + OUT)


if __name__ == "__main__":
    main()
