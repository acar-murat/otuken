"""Packs the ground textures for Terrain3D (the distant steppe and Ötüken mountain).

Terrain3D wants every texture the same size, albedo with height in alpha and normal with
roughness in alpha. Run with Blender's Python (it has numpy):

    blender -b --python tools/textures/pack_terrain.py

Reads assets/textures/*_col.jpg, *_nrm.jpg, *_disp.jpg and writes
assets/textures/terrain/{grass,rock,snow}_{alb,nrm}.png at 512 px.
"""
import os

import bpy
import numpy as np

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
SRC = os.path.join(ROOT, "assets", "textures")
OUT = os.path.join(SRC, "terrain")
SIZE = 512


def load(name):
    img = bpy.data.images.load(os.path.join(SRC, name))
    img.scale(SIZE, SIZE)
    a = np.array(img.pixels[:], dtype=np.float32).reshape(SIZE, SIZE, 4)
    bpy.data.images.remove(img)
    return a


def save(name, a):
    img = bpy.data.images.new(name, SIZE, SIZE, alpha=True)
    img.pixels[:] = np.clip(a, 0.0, 1.0).ravel()
    img.filepath_raw = os.path.join(OUT, name + ".png")
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def pack(col, disp, nrm, rough):
    alb = col.copy()
    alb[..., 3] = disp[..., 0]
    n = nrm.copy()
    n[..., 3] = rough
    return alb, n


os.makedirs(OUT, exist_ok=True)
for key in ("grass", "rock"):
    alb, n = pack(load(key + "_col.jpg"), load(key + "_disp.jpg"), load(key + "_nrm.jpg"), 0.9)
    save(key + "_alb", alb)
    save(key + "_nrm", n)

# Snow lying over rock: the rock's shapes, pale and slightly blue, with softened normals.
rock = load("rock_col.jpg")
grey = rock[..., :3].mean(axis=2, keepdims=True)
snow = np.concatenate([grey * 0.25 + np.array([0.70, 0.74, 0.80]) , np.ones_like(grey)], axis=2)
disp = load("rock_disp.jpg")
flat = np.array([0.5, 0.5, 1.0, 1.0], dtype=np.float32)
nrm = load("rock_nrm.jpg") * 0.4 + flat * 0.6
alb, n = pack(snow, disp, nrm, 0.55)
save("snow_alb", alb)
save("snow_nrm", n)
print("packed terrain textures into", OUT)
