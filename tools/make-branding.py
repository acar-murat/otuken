#!/usr/bin/env python3
"""Generate the app icons, launch images and splash from the Ötüken logo set.

Usage: python tools/make-branding.py <source AppIcon folder>
The source folder holds icon_1024.png, fg_432.png, bg_432.png, logo_256.png, logo_512.png,
logo_round.png and splash.png. Needs Pillow. Output paths follow the engine's conventions:
  Build/Windows/Application.ico            packaged exe icon (UEBuildWindows)
  Content/Splash/Splash.bmp, EdSplash.bmp  game and editor splash (staged by the Windows platform)
  Build/Android/res/drawable*/             launcher icon (the manifest uses @drawable/icon),
                                           adaptive icon layers and the landscape launch image
  Build/IOS/Resources/Graphics/            app icons (Icon*.png) and LaunchScreenIOS.png
  Resources/Branding/                      logos for the UI module (outside Content)
"""
import os
import shutil
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
BG = (14, 25, 30)  # the icon's background colour


def out(*parts):
    path = os.path.join(ROOT, *parts)
    os.makedirs(os.path.dirname(path), exist_ok=True)
    return path


def resized(img, size):
    return img.resize((size, size), Image.LANCZOS)


def on_background(img, canvas, logo_size):
    """Centre an RGBA image, scaled to logo_size, on a solid canvas (w, h) with no alpha."""
    base = Image.new("RGB", canvas, BG)
    logo = resized(img.convert("RGBA"), logo_size)
    base.paste(logo, ((canvas[0] - logo_size) // 2, (canvas[1] - logo_size) // 2), logo)
    return base


def main(src):
    icon = Image.open(os.path.join(src, "icon_1024.png")).convert("RGB")
    fg = Image.open(os.path.join(src, "fg_432.png")).convert("RGBA")
    bg = Image.open(os.path.join(src, "bg_432.png")).convert("RGB")
    splash = Image.open(os.path.join(src, "splash.png")).convert("RGBA")

    # Windows: multi-size icon and splash bitmaps.
    icon.save(out("Build", "Windows", "Application.ico"),
              sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 96, 128, 256)])
    win_splash = on_background(splash, (480, 480), 480)
    win_splash.save(out("Content", "Splash", "Splash.bmp"))
    win_splash.save(out("Content", "Splash", "EdSplash.bmp"))

    # Android: legacy launcher icons per density.
    for folder, size in (("drawable", 48), ("drawable-ldpi", 36), ("drawable-mdpi", 48),
                         ("drawable-hdpi", 72), ("drawable-xhdpi", 96),
                         ("drawable-xxhdpi", 144), ("drawable-xxxhdpi", 192)):
        resized(icon, size).save(out("Build", "Android", "res", folder, "icon.png"))
    # Adaptive icon layers (108 dp) per density; API 26+ picks drawable-anydpi-v26/icon.xml.
    for folder, size in (("drawable-mdpi", 108), ("drawable-hdpi", 162), ("drawable-xhdpi", 216),
                         ("drawable-xxhdpi", 324), ("drawable-xxxhdpi", 432)):
        resized(fg, size).save(out("Build", "Android", "res", folder, "icon_foreground.png"))
        resized(bg, size).save(out("Build", "Android", "res", folder, "icon_background.png"))
    with open(out("Build", "Android", "res", "drawable-anydpi-v26", "icon.xml"), "w", newline="\n") as f:
        f.write('<?xml version="1.0" encoding="utf-8"?>\n'
                '<adaptive-icon xmlns:android="http://schemas.android.com/apk/res/android">\n'
                '    <background android:drawable="@drawable/icon_background" />\n'
                '    <foreground android:drawable="@drawable/icon_foreground" />\n'
                '</adaptive-icon>\n')
    # Landscape launch image (the game is SensorLandscape).
    on_background(splash, (1280, 720), 720).save(
        out("Build", "Android", "res", "drawable", "splashscreen_landscape.png"))

    # iOS: icons the engine copies into AppIcon.appiconset, and the launch image.
    for name, size in (("Icon20@2x", 40), ("Icon20@3x", 60), ("Icon29@2x", 58), ("Icon29@3x", 87),
                       ("Icon40@2x", 80), ("Icon40@3x", 120), ("Icon60@2x", 120), ("Icon60@3x", 180),
                       ("Icon76@2x", 152), ("Icon83.5@2x", 167), ("Icon1024", 1024)):
        resized(icon, size).save(out("Build", "IOS", "Resources", "Graphics", name + ".png"))
    on_background(splash, (1024, 1024), 1024).save(
        out("Build", "IOS", "Resources", "Graphics", "LaunchScreenIOS.png"))

    # Logos for the future UI module, kept outside Content.
    for name in ("logo_256.png", "logo_512.png", "logo_round.png", "splash.png", "icon_1024.png"):
        shutil.copyfile(os.path.join(src, name), out("Resources", "Branding", name))


if __name__ == "__main__":
    if len(sys.argv) != 2:
        sys.exit(__doc__)
    main(sys.argv[1])
