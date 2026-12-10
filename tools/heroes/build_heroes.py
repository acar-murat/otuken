"""Builds the Ötüken heroes as rigged, animated glTF files for Godot.

    blender -b --python tools/heroes/build_heroes.py -- [hero ...] [--render DIR] [--out DIR]

Bodies come from MPFB (MakeHuman for Blender) with the CC0 makehuman_system_assets pack. All gear, materials and
animations are generated here. Output: assets/heroes/<key>.glb with the actions idle, run, attack.
"""
import math
import os
import random
import sys

import bpy
from mathutils import Matrix, Quaternion, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import mh  # noqa: E402
import gear as G  # noqa: E402
import anim  # noqa: E402

ROOT = os.path.normpath(os.path.join(HERE, "..", ".."))
V = Vector


# ============================================================== materials and textures

def texture(name, size, fn):
    """A generated image: fn(u, v) -> (r, g, b) in 0..1."""
    img = bpy.data.images.new(name, size, size, alpha=False)
    px = [0.0] * (size * size * 4)
    for j in range(size):
        v = (j + 0.5) / size
        for i in range(size):
            r, g, b = fn((i + 0.5) / size, v)
            k = (j * size + i) * 4
            px[k], px[k + 1], px[k + 2], px[k + 3] = r, g, b, 1.0
    img.pixels.foreach_set(px)
    img.pack()
    return img


def tex_material(name, img, rough=0.6, metal=0.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes.get("Principled BSDF")
    t = nt.nodes.new("ShaderNodeTexImage")
    t.image = img
    nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    m.use_backface_culling = False
    return m


def lamellar(name, base, rows=10, cols=26, seed=1, rough=0.45, metal=0.85):
    """Rows of small overlapping plates with laces between them (Turkic and Saka lamellar armour)."""
    rnd = random.Random(seed)
    shade = {(i, j): 0.82 + 0.3 * rnd.random() for i in range(cols + 1) for j in range(rows + 1)}

    def fn(u, v):
        j = int(v * rows)
        fv = v * rows - j
        uu = u * cols + (0.5 if j % 2 else 0.0)
        i = int(uu)
        fu = uu - i
        k = shade[(i % cols, j)]
        edge = min(fu, 1 - fu) * 2.6, min(fv, 1 - fv) * 1.6
        e = min(1.0, min(edge) * 4.0)
        top = 0.75 + 0.25 * fv  # each row is lit from above and shadowed under the next
        lace = 1.0 if (abs(fu - 0.5) > 0.06 or fv > 0.25) else 0.35
        rivet = 0.55 if ((fu - 0.5) ** 2 + (fv - 0.78) ** 2) < 0.004 else 1.0
        s = k * (0.25 + 0.75 * e) * top * lace * rivet
        return base[0] * s, base[1] * s, base[2] * s
    return tex_material(name, texture(name, 256, fn), rough, metal)


def cloth(name, base, seed=2, weave=64, trim=None, trim_w=0.06, rough=0.85):
    """Woven cloth with a little colour noise; trim paints a border band at the bottom of the UV space."""
    rnd = random.Random(seed)
    noise = [0.92 + 0.12 * rnd.random() for _ in range(64 * 64)]

    def fn(u, v):
        n = noise[int(v * 64) % 64 * 64 + int(u * 64) % 64]
        w = 0.93 + 0.07 * (math.sin(u * weave * math.pi * 2) * math.sin(v * weave * math.pi * 2))
        c = base
        if trim and v < trim_w:
            c = trim
            stripe = 0.8 if abs(v - trim_w * 0.5) < trim_w * 0.12 else 1.0
            return c[0] * stripe * n, c[1] * stripe * n, c[2] * stripe * n
        return c[0] * n * w, c[1] * n * w, c[2] * n * w
    return tex_material(name, texture(name, 256, fn), rough, 0.0)


def fur(name, base, tip, seed=3, rough=0.95):
    rnd = random.Random(seed)
    strands = [rnd.random() for _ in range(128 * 32)]

    def fn(u, v):
        s = strands[int(u * 128) % 128 * 32 + int(v * 32) % 32]
        f = (v * 32) % 1.0
        t = min(1.0, max(0.0, s * 0.6 + f * 0.6))
        c = [base[i] * (1 - t) + tip[i] * t for i in range(3)]
        d = 0.7 + 0.3 * s
        return c[0] * d, c[1] * d, c[2] * d
    return tex_material(name, texture(name, 256, fn), rough, 0.0)


def flat(name, color, rough=0.6, metal=0.0, emit=None, strength=2.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    b = m.node_tree.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = (*color, 1.0)
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if emit:
        b.inputs["Emission Color"].default_value = (*emit, 1.0)
        b.inputs["Emission Strength"].default_value = strength
    m.use_backface_culling = False
    return m


GOLD = ((0.83, 0.62, 0.25), 0.3, 1.0)
BRONZE = ((0.62, 0.42, 0.22), 0.4, 1.0)
IRON = ((0.42, 0.43, 0.45), 0.45, 1.0)
LEATHER = ((0.24, 0.14, 0.08), 0.75, 0.0)
DARK_LEATHER = ((0.10, 0.07, 0.05), 0.7, 0.0)
WOOD = ((0.33, 0.21, 0.12), 0.8, 0.0)
BONE = ((0.85, 0.80, 0.68), 0.6, 0.0)


def mat(name, spec, **kw):
    return flat(name, spec[0], spec[1], spec[2], **kw)


def cyl_uv(ob, center: Vector, ru=1.0, rv=1.0, z0=0.0, along=None):
    """Cylindrical UVs around a vertical axis through center (seam at the back), v along z."""
    me = ob.data
    if not me.uv_layers:
        me.uv_layers.new(name="UVMap")
    uv = me.uv_layers.active.data
    for poly in me.polygons:
        us = []
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            a = math.atan2(co.x - center.x, -(co.y - center.y))  # 0 at the front, ±pi at the back
            us.append((a / (2 * math.pi) + 0.5, li, co))
        # Keep a face from wrapping across the seam.
        lo = min(u for u, _, _ in us)
        hi = max(u for u, _, _ in us)
        for u, li, co in us:
            if hi - lo > 0.5 and u < 0.5:
                u += 1.0
            vv = (co.z - z0) if along is None else (co - center).dot(along)
            uv[li].uv = (u * ru, vv * rv)


# ============================================================== the body

def downsize(img, size, fmt="JPEG"):
    if img.size[0] > size:
        img.scale(size, size)
    img.pack()
    return img


def prepare(spec):
    mh.clear_scene()
    basemesh, rig = mh.build_human(spec, proxy=spec.get("proxy", "male_generic" if spec["male"] else "female_generic"))
    rig.name = spec["key"]
    meshes = [o for o in bpy.data.objects if o.type == "MESH" and o is not basemesh]
    bpy.data.objects.remove(basemesh, do_unlink=True)
    ctx = {"rig": rig, "spec": spec, "hide": set(), "shells": [], "parts": []}
    tint = spec.get("skin_tint", (1, 1, 1, 1))
    for o in meshes:
        # Bake the object transform into the mesh so every part shares the rig's space.
        mw = o.matrix_world.copy()
        o.parent = None
        o.data.transform(mw)
        o.matrix_world = Matrix()
        o.parent = rig
        o.matrix_parent_inverse = Matrix()
        n = o.name.lower()
        if "generic" in n or "proxy" in n or "muscle" in n or n.endswith(("1591", "1605")):
            o.name = spec["key"] + "_body"
            tex = mh.mhmat_texture(spec["skin"], "skins")
            m = mh.pbr(spec["key"] + "_skin", tex=tex, rough=0.55, tint=tint)
            downsize(m.node_tree.nodes["Image Texture"].image, 1024)
            mh.set_material(o, m)
            ctx["body"] = o
        elif "low-poly" in n:
            o.name = spec["key"] + "_eyes"
            tex = os.path.join(os.path.dirname(mh.mhmat_texture(spec["skin"], "skins")), "..", "..", "eyes",
                               "materials", spec.get("eye_color", "brown") + "_eye.png")
            m = mh.pbr(spec["key"] + "_eye", tex=os.path.normpath(tex), rough=0.15,
                       tint=spec.get("eye_tint"))
            downsize(m.node_tree.nodes["Image Texture"].image, 256)
            mh.set_material(o, m)
            ctx["eyes"] = o
        elif "eyebrow" in n or "eyelash" in n:
            kind = "eyebrows" if "eyebrow" in n else "eyelashes"
            asset = o.name.split(".")[-1]
            m = mh.pbr(o.name, tex=_asset_png(asset, kind), alpha="CLIP", rough=0.9,
                       tint=spec.get("hair_tint") if kind == "eyebrows" else None)
            mh.set_material(o, m)
        else:  # hair
            asset = spec["hair"]
            m = mh.pbr(spec["key"] + "_hair", tex=mh.mhmat_texture(asset, "hair"), alpha="CLIP", rough=0.6,
                       tint=spec.get("hair_tint"))
            downsize(m.node_tree.nodes["Image Texture"].image, 1024)
            mh.set_material(o, m)
            ctx["hair"] = o
    # Joints and head size.
    ctx["J"] = {b.name: b.head_local.copy() for b in rig.data.bones}
    ctx["T"] = {b.name: b.tail_local.copy() for b in rig.data.bones}
    body = ctx["body"]
    hv = [body.matrix_world @ v.co for v in body.data.vertices if G.group_weight(body, v, ["head"]) > 0.6]
    ctx["head_min"] = V((min(p.x for p in hv), min(p.y for p in hv), min(p.z for p in hv)))
    ctx["head_max"] = V((max(p.x for p in hv), max(p.y for p in hv), max(p.z for p in hv)))
    ctx["top"] = max((body.matrix_world @ v.co).z for v in body.data.vertices)
    return ctx


def _asset_png(asset, kind):
    from bl_ext.user_default.mpfb.services.assetservice import AssetService
    p = AssetService.find_asset_absolute_path(asset + ".mhclo", asset_subdir=kind)
    return os.path.join(os.path.dirname(p), asset + ".png") if p else None


def shell(ctx, name, groups, offset, material, thr=0.5, keep=None, cover=True, uv=None, relax=None, relax_iter=12):
    """A garment from the body. Later (outer) shells hide the faces of earlier ones they cover."""
    body = ctx["body"]
    # Tag each body face with its index once, so shells remember where they came from.
    me = body.data
    if "orig" not in me.attributes:
        a = me.attributes.new("orig", "INT", "FACE")
        a.data.foreach_set("value", list(range(len(me.polygons))))
    hide = set()
    ob = G.shell(ctx["spec"]["key"] + "_" + name, body, ctx["rig"], groups, offset, material, thr, keep,
                 hide if cover else None, relax=relax, relax_iter=relax_iter)
    if uv:
        uv(ob)
    ctx["shells"].append((ob, hide))
    ctx["parts"].append(ob)
    return ob


def finish_shells(ctx):
    body = ctx["body"]
    allhide = set()
    for i, (ob, hide) in enumerate(ctx["shells"]):
        allhide |= hide
        if ob is None:
            continue
        # Remove the faces of this shell that a later shell covers.
        later = set()
        for ob2, h2 in ctx["shells"][i + 1:]:
            if ob2 is not None:
                later |= h2
        if later:
            orig = ob.data.attributes["orig"].data
            G.delete_faces(ob, {p.index for p in ob.data.polygons if orig[p.index].value in later})
    G.delete_faces(body, allhide)


def part(ctx, ob, bone=None, weights=None):
    if bone:
        G.rigid(ob, ctx["rig"], bone)
    elif weights:
        G.blended(ob, ctx["rig"], weights)
    ctx["parts"].append(ob)
    return ob


# ------------------------------------------------------------- common gear

def hand_grip(ctx, side):
    """Centre of the closed fist (between the palm and the finger roots)."""
    J = ctx["J"]
    h = J["hand_" + side]
    m = J["middle_01_" + side]
    return h.lerp(m, 0.75) + V((0, 0, -0.025))


def forearm_axis(ctx, side):
    J = ctx["J"]
    return (J["hand_" + side] - J["lowerarm_" + side]).normalized()


def neck_ring(ctx, name, material, r=0.075, thick=0.012, z_off=-0.03, bone="neck_01"):
    J = ctx["J"]
    c = J["neck_01"] + V((0, 0.0, z_off))
    pts = [c + V((math.cos(a) * r, math.sin(a) * r * 0.9 + 0.01, -0.012 * math.cos(a))) for a in
           [2 * math.pi * i / 20 for i in range(21)]]
    return part(ctx, G.sweep(name, pts, [thick] * 21, material, sides=6, cap=False), bone="spine_03")


def girth(ctx, z, band=0.015):
    """Half-width, half-depth and centre (y) of the body at height z (arms excluded)."""
    body = ctx["body"]
    pts = [body.matrix_world @ v.co for v in body.data.vertices
           if abs((body.matrix_world @ v.co).z - z) < band and G.group_weight(body, v, TORSO + LEGS) > 0.7]
    xs = [abs(p.x) for p in pts]
    ys = [p.y for p in pts]
    return max(xs), (max(ys) - min(ys)) * 0.5, (max(ys) + min(ys)) * 0.5


def belt(ctx, name, material, z, rx=None, ry=None, w=0.05, cy=None, plaques=None, plaque_mat=None, pad=0.026):
    mx, my, mc = girth(ctx, z)
    rx, ry, cy = mx + pad, my + pad, mc
    t = 0.012
    b = G.lathe(name, [(1.0 - t / rx, -w / 2), (1.0, -w / 2), (1.0, w / 2), (1.0 - t / rx, w / 2)], material,
                sides=28, center=V((0, cy, z)), scale=(rx, ry, 1.0), cap_top=False, cap_bottom=False, smooth=False)
    objs = [b]
    if plaques:
        for k in range(plaques):
            a = -math.pi / 2 + (k - (plaques - 1) / 2) * 0.32
            c = V((math.cos(a) * (rx + 0.006), cy + math.sin(a) * (ry + 0.006), z))
            objs.append(G.box(name + "_p%d" % k, c, (0.045, 0.012, w * 1.05), plaque_mat,
                              rot=(0, 0, math.degrees(a) + 90), bevel=0.004))
    ob = G.join(name, objs)
    return part(ctx, ob, bone="pelvis")


def pauldron(ctx, name, side, material, size=1.0, layers=3):
    """Layered shoulder plates over the upper arm."""
    J = ctx["J"]
    a = J["upperarm_" + side]
    d = (J["lowerarm_" + side] - a).normalized()
    out = V((1 if side == "l" else -1, 0, 0))
    objs = []
    for i in range(layers):
        s = size * (1.0 - 0.12 * i)
        c = a + d * (0.03 + 0.055 * i) + V((0, 0, 0.035 - 0.008 * i)) + out * 0.015
        o = G.lathe(name + str(i), [(0.0, 0.075 * s), (0.05 * s, 0.07 * s), (0.085 * s, 0.035 * s), (0.1 * s, 0.0),
                                    (0.1 * s, -0.012)], material, sides=14, scale=(1.0, 0.95, 1.0), cap_top=False, cap_bottom=False)
        q = V((0, 0, 1)).rotation_difference((out * 0.65 + V((0, 0, 1)) * 0.6 - d * 0.25).normalized())
        G.transform(o, Matrix.Translation(c) @ q.to_matrix().to_4x4())
        objs.append(o)
    return part(ctx, G.join(name, objs), bone="upperarm_" + side)


def round_shield(ctx, name, side, face_mat, rim_mat, boss_mat, radius=0.34):
    J = ctx["J"]
    a, b = J["lowerarm_" + side], J["hand_" + side]
    d = (b - a).normalized()
    out = V((1 if side == "l" else -1, 0, 0))
    n = (out - d * d.dot(out)).normalized()
    c = a.lerp(b, 0.5) + n * 0.065
    face = G.lathe(name + "_face", [(0.0, 0.06), (radius * 0.4, 0.05), (radius * 0.8, 0.025), (radius, 0.0),
                                    (radius, -0.02), (0.0, -0.005)], face_mat, sides=28)
    rim = G.sweep(name + "_rim", [V((math.cos(t) * radius, math.sin(t) * radius, 0.0)) for t in
                                  [2 * math.pi * i / 28 for i in range(29)]], [0.015] * 29, rim_mat, sides=6, cap=False)
    boss = G.lathe(name + "_boss", [(0.0, 0.11), (0.05, 0.095), (0.075, 0.07), (0.08, 0.055)], boss_mat, sides=14)
    studs = []
    for k in range(8):
        t = 2 * math.pi * k / 8
        studs.append(G.sphere(name + "_s%d" % k, V((math.cos(t) * radius * 0.72, math.sin(t) * radius * 0.72, 0.035)),
                              0.016, boss_mat, seg=6, rings=4))
    ob = G.join(name, [face, rim, boss] + studs)
    q = V((0, 0, 1)).rotation_difference(n)
    G.transform(ob, Matrix.Translation(c) @ q.to_matrix().to_4x4())
    return part(ctx, ob, bone="lowerarm_" + side)


def hat_frame(ctx, depth=0.075):
    """Centre and radii of the skull where a cap sits: `depth` below the crown, above the brow."""
    body = ctx["body"]
    z = ctx["top"] - depth
    band = [body.matrix_world @ v.co for v in body.data.vertices if abs((body.matrix_world @ v.co).z - z) < 0.01]
    lo = V((min(p.x for p in band), min(p.y for p in band), z))
    hi = V((max(p.x for p in band), max(p.y for p in band), z))
    return V((0.0, (lo.y + hi.y) * 0.5, z)), (hi.x - lo.x) * 0.5, (hi.y - lo.y) * 0.5, ctx["top"]


# ============================================================== heroes

TORSO = ["pelvis", "spine_01", "spine_02", "spine_03", "clavicle_l", "clavicle_r"]
ARMS = ["upperarm_l", "upperarm_r", "lowerarm_l", "lowerarm_r"]
UPPER_ARMS = ["upperarm_l", "upperarm_r"]
LEGS = ["thigh_l", "thigh_r", "calf_l", "calf_r"]
FEET = ["foot_l", "foot_r", "ball_l", "ball_r"]


def body_uv(o):
    cyl_uv(o, V((0, 0.02, 0)), ru=2, rv=2.5)


def hide_region(ctx, groups, keep, thr=0.5):
    """Removes body faces that will never be seen (under shoes, masks)."""
    body = ctx["body"]
    sel = {v.index for v in body.data.vertices
           if G.group_weight(body, v, groups) >= thr and keep(body.matrix_world @ v.co)}
    faces = {p.index for p in body.data.polygons if all(i in sel for i in p.vertices)}
    ctx["shells"].append((None, faces))


def trousers(ctx, material, offset=0.008):
    J = ctx["J"]
    shell(ctx, "trousers", LEGS + ["pelvis"], offset, material,
          keep=lambda c: J["calf_l"].z - 0.25 < c.z < J["pelvis"].z + 0.07, uv=body_uv)


def boots(ctx, material, below_knee=0.1, sole=None):
    """Leg of the boot from the body; the foot is a smooth modelled shoe (a foot shell keeps the toes)."""
    J = ctx["J"]
    top = J["calf_l"].z - below_knee
    shell(ctx, "boots", ["calf_l", "calf_r"] + FEET, 0.017, material, thr=0.3,
          keep=lambda c: 0.07 < c.z < top, uv=body_uv)
    body = ctx["body"]
    sole = sole or mat("sole", ((0.05, 0.04, 0.03), 0.8, 0.0))
    for s in ("l", "r"):
        pts = [body.matrix_world @ v.co for v in body.data.vertices
               if G.group_weight(body, v, ["foot_" + s, "ball_" + s]) > 0.5 and (body.matrix_world @ v.co).z < 0.14]
        lo = V((min(p.x for p in pts), min(p.y for p in pts), 0.0))
        hi = V((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        c = (lo + hi) * 0.5
        size = hi - lo
        shoe = G.sphere("shoe_" + s, V((c.x, c.y - 0.006, 0.0)), 1.0, material, seg=18, rings=10,
                        scale=(size.x * 0.62, size.y * 0.56, min(0.13, size.z + 0.03)))
        for v in shoe.data.vertices:
            if v.co.z < 0.012:
                v.co.z = 0.012
        sl = G.box("sole_" + s, V((c.x, c.y - 0.006, 0.006)), (size.x * 1.0, size.y * 1.02, 0.012), sole, bevel=0.005)
        ball = J["ball_" + s]

        def fn(co, ball=ball, s=s):
            k = max(0.0, min(1.0, (ball.y + 0.03 - co.y) / 0.06))
            return {"foot_" + s: 1.0 - k, "ball_" + s: k}
        part(ctx, G.join("shoe_" + s, [shoe, sl]), weights=fn)
    hide_region(ctx, FEET, lambda c: c.z < 0.1, thr=0.3)


def kaftan(ctx, name, material, sleeves=True, z_min=None, offset=0.012, neck=0.035):
    J = ctx["J"]
    z_min = J["pelvis"].z - 0.06 if z_min is None else J["pelvis"].z + z_min
    groups = TORSO + (ARMS if sleeves else [])
    return shell(ctx, name, groups, offset, material, thr=0.4,
                 keep=lambda c: z_min < c.z < J["neck_01"].z - neck + 0.05,
                 uv=lambda o: cyl_uv(o, V((0, 0.02, 0)), ru=2, rv=2.5, z0=1.0))


def robe_skirt(ctx, name, material, hem_z, r_top=None, r_hem=None, slit=0.0, flare=0.25, depth=0.78, rows=6,
               ragged=0.0, seed=4):
    J = ctx["J"]
    if hem_z < J["calf_l"].z - 0.15 and slit == 0.0:
        # A closed robe to the ankles: the legs under it are never seen, and would poke through when running.
        hide_region(ctx, LEGS, lambda c: hem_z + 0.08 < c.z < J["pelvis"].z - 0.08, thr=0.6)
    # Wide enough for the hips (with the thighs a little forward when running).
    hx, hy, _ = girth(ctx, J["pelvis"].z - 0.06)
    need = max(hx, hy / depth) + 0.035
    r_top = max(r_top or 0.0, need)
    r_hem = max(r_hem or 0.0, r_top + 0.08)
    sk = G.skirt(ctx["spec"]["key"] + "_" + name, ctx["rig"], J["pelvis"].z + 0.03, hem_z, r_top, r_hem, material,
                 center=V((0, 0.02, 0)), front_open=slit, flare_back=flare, depth=depth, rows=rows)
    if ragged > 0:
        rnd = random.Random(seed)
        for v in sk.data.vertices:
            if v.co.z < hem_z + 0.01:
                v.co.z += rnd.random() * ragged
    cyl_uv(sk, V((0, 0.02, 0)), ru=2, rv=-2.0, z0=hem_z)
    return part(ctx, sk)


def cloak(ctx, name, material, hem_z, width_top=0.4, width_hem=0.62, rows=8, cols=10, ragged=0.0, seed=5,
          collar=0.0):
    """A cape hanging from the shoulders behind the hero; weighted to the upper spine, easing into the hips."""
    J = ctx["J"]
    body = ctx["body"]
    top_z = J["clavicle_l"].z + 0.02
    back_y = max((body.matrix_world @ v.co).y for v in body.data.vertices
                 if abs((body.matrix_world @ v.co).z - (top_z - 0.25)) < 0.03) + 0.03
    rnd = random.Random(seed)
    import bmesh
    bm = bmesh.new()
    grid = []
    for j in range(rows + 1):
        f = j / rows
        z = top_z + (hem_z - top_z) * f
        w = width_top + (width_hem - width_top) * f ** 0.7
        row = []
        for i in range(cols + 1):
            u = i / cols - 0.5
            y = back_y + 0.06 * f + (0.13 - 0.1 * f) * (abs(u) * 2) ** 2 * -1 + 0.05 * f * (abs(u) * 2) ** 2
            if j == 0:
                y = back_y - 0.06 - 0.12 * (abs(u) * 2) ** 2  # over the shoulders
                z = top_z + 0.03 - 0.06 * (abs(u) * 2) ** 2
            zz = z + (rnd.random() * ragged if j == rows else 0.0)
            row.append(bm.verts.new((u * w, y, zz)))
        grid.append(row)
    for j in range(rows):
        for i in range(cols):
            bm.faces.new((grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]))
    ob = G._obj(ctx["spec"]["key"] + "_" + name, bm, material)
    cyl_uv(ob, V((0, 0, 0)), ru=3, rv=2)
    span = top_z - hem_z

    def fn(co):
        f = max(0.0, min(1.0, (top_z - co.z) / span))
        side = co.x
        w = {"spine_03": max(0.0, 1.0 - f * 2.5), "spine_02": max(0.0, 1 - abs(f - 0.35) * 4),
             "spine_01": max(0.0, 1 - abs(f - 0.55) * 4), "pelvis": max(0.0, (f - 0.5) * 2)}
        if f < 0.12:
            w["clavicle_l" if side > 0 else "clavicle_r"] = min(1.0, abs(side) * 5)
        if f > 0.7:
            w["thigh_l" if side > 0 else "thigh_r"] = (f - 0.7) * 0.8
        return w
    part(ctx, ob, weights=fn)
    if collar > 0:
        fur_c = G.lathe(name + "_collar", [(1.0, -0.04), (1.15, 0.0), (1.0, 0.05)], material, sides=18,
                        center=V((0, J["neck_01"].y + 0.02, J["neck_01"].z - 0.07)), scale=(0.16 * collar, 0.13 * collar, 1.0),
                        cap_top=False, cap_bottom=False)
        part(ctx, fur_c, bone="spine_03")
    return ob


def horn_pair(ctx, name, material, base_off=(0.06, 0.02, 0.06), path=((0.05, 0.0, 0.02), (0.07, 0.02, 0.07),
              (0.05, 0.04, 0.13), (0.02, 0.03, 0.17)), r0=0.025, scale=1.0):
    """Two curved horns from the brow line. path: offsets (left side) from the base, in metres."""
    c, rx, ry, top = hat_frame(ctx, depth=0.06)
    objs = []
    for sgn in (1, -1):
        base = c + V((sgn * base_off[0] * scale / 1.0 + sgn * rx * 0.35, base_off[1], base_off[2] * 0))
        pts = [base]
        for o in path:
            pts.append(base + V((sgn * o[0], o[1], o[2])) * scale)
        rad = [r0 * scale * (1 - i / len(pts)) ** 0.9 + 0.002 for i in range(len(pts))]
        rad[-1] = 0.0
        objs.append(G.sweep(name + str(sgn), pts, rad, material, sides=8))
    return part(ctx, G.join(name, objs), bone="head")


def beard(ctx, name, material, length=0.12):
    """A beard from the chin and throat with a moustache, measured from the lips so the mouth stays clear."""
    J = ctx["J"]
    body = ctx["body"]
    lips = [body.matrix_world @ v.co for v in body.data.vertices if G.group_weight(body, v, ["lips"]) > 0.5]
    lz0 = min(p.z for p in lips)
    lz1 = max(p.z for p in lips)
    lw = max(abs(p.x) for p in lips)
    ly = min(p.y for p in lips)

    def keep(c):
        if c.y > ly + 0.075 or c.z < J["neck_01"].z + 0.02:
            return False
        chin = c.z < lz0 - 0.006 and abs(c.x) < lw + 0.06
        jaw = c.z < lz1 and abs(c.x) > lw + 0.012 and c.y > ly + 0.012
        moustache = lz1 - 0.002 < c.z < lz1 + 0.013 and abs(c.x) < lw + 0.008 and c.y < ly + 0.025
        return chin or jaw or moustache

    def off(c):
        return 0.007 + max(0.0, lz0 - c.z) * 0.45

    ob = shell(ctx, name, ["head", "neck_01", "lips"], off, material, thr=0.5, keep=keep, cover=False,
               uv=lambda o: cyl_uv(o, V((0, -0.05, 0)), ru=6, rv=6))
    low = min(v.co.z for v in ob.data.vertices)
    for v in ob.data.vertices:
        k = max(0.0, 1.0 - (v.co.z - low) / 0.07)
        v.co.z -= k * length * 0.6
        v.co.x *= 1.0 - k * 0.4
    return ob


def claws(ctx, side, material, length=0.13):
    """Steel claw blades over the finger tips."""
    rig = ctx["rig"]
    objs = []
    for f in ("index", "middle", "ring"):
        b = rig.data.bones.get("%s_03_%s" % (f, side))
        if not b:
            continue
        d = (b.tail_local - b.head_local).normalized()
        a = b.head_local
        e = b.tail_local + d * length
        mid = a.lerp(e, 0.55) + V((0, 0, -0.012))
        objs.append(G.sweep("claw", [a, mid, e], [0.008, 0.007, 0.0], material, sides=4, flat=0.35,
                            up=V((0, 0, 1)), smooth=False))
    ob = G.join("%s_claws_%s" % (ctx["spec"]["key"], side), objs)
    # Bind each blade to its finger tip bone by nearest bone.
    J = ctx["J"]
    tips = {("%s_03_%s" % (f, side)): J["%s_03_%s" % (f, side)] for f in ("index", "middle", "ring")}

    def fn(co):
        best = min(tips.items(), key=lambda kv: (kv[1] - co).length)
        return {best[0]: 1.0}
    return part(ctx, ob, weights=fn)


def bow(ctx, name, wood_mat, horn_mat, string_mat, side="l", pose_kit="archer"):
    """A Turkic composite recurve bow, upright in the hand at full draw."""
    rig = ctx["rig"]
    g = hand_grip(ctx, side)
    up = anim.held(rig, anim.merge(anim.idle_pose(rig, pose_kit), anim.arms_archer(0, 1.0)), "hand_" + side, (0, 0, 1))
    fwd = anim.held(rig, anim.merge(anim.idle_pose(rig, pose_kit), anim.arms_archer(0, 1.0)), "hand_" + side,
                    (0, -1, 0))
    up = (up - fwd * fwd.dot(up)).normalized()
    pts, rad = [], []
    for i in range(-10, 11):
        t = i / 10.0
        # Limbs bend back towards the archer, then the tips (siyah) recurve forward.
        back = 0.07 * (abs(t) ** 1.3) - 0.11 * max(0.0, abs(t) - 0.78) / 0.22
        pts.append(g + up * (t * 0.62) - fwd * (back - 0.02))
        rad.append(0.017 if abs(t) < 0.15 else (0.013 if abs(t) < 0.8 else 0.009))
    limb = G.sweep(name + "_limb", pts, rad, wood_mat, sides=6, flat=0.55, up=fwd)
    grip = G.sweep(name + "_grip", [g - up * 0.06, g + up * 0.06], [0.02, 0.02], horn_mat, sides=8)
    string = G.sweep(name + "_string", [pts[1], pts[-2]], [0.0025, 0.0025], string_mat, sides=4)
    return part(ctx, G.join(name, [limb, grip, string]), bone="hand_" + side)


def quiver(ctx, name, leather, arrow_mat, fletch_mat):
    """A quiver on the right hip, full of arrows."""
    J = ctx["J"]
    base = J["thigh_r"] + V((-0.13, 0.06, -0.12))
    top = base + V((-0.02, 0.1, 0.55)).normalized() * 0.5
    case = G.sweep(name + "_case", [base, base.lerp(top, 0.5), top], [0.055, 0.06, 0.065], leather, sides=10)
    objs = [case]
    rnd = random.Random(11)
    d = (top - base).normalized()
    for k in range(7):
        o = V(((rnd.random() - 0.5) * 0.06, (rnd.random() - 0.5) * 0.05, 0))
        a = top + o - d * 0.05
        b = top + o + d * (0.14 + 0.03 * rnd.random())
        objs.append(G.sweep("shaft", [a, b], [0.004, 0.004], arrow_mat, sides=4))
        objs.append(G.box("fl", b - d * 0.03, (0.003, 0.02, 0.05), fletch_mat, rot=(0, 0, 30 * k)))
    return part(ctx, G.join(name, objs), bone="pelvis")


def staff(ctx, name, shaft_mat, head_objs_fn, side="r", kit="healer", length=1.7, lean=(0, -0.08, 1)):
    """A staff upright in the hand at rest; head_objs_fn(top, up) builds the head."""
    rig = ctx["rig"]
    g = hand_grip(ctx, side)
    up = anim.held(rig, anim.idle_pose(rig, kit), "hand_" + side, lean)
    bottom = g - up * (length * 0.55)
    top = g + up * (length * 0.45)
    shaft = G.sweep(name + "_shaft", [bottom, g, top], [0.016, 0.019, 0.017], shaft_mat, sides=8)
    return part(ctx, G.join(name, [shaft] + head_objs_fn(top, up)), bone="hand_" + side)


def wings(ctx, name, material, tip_mat, span=0.75, feathers=12):
    """Swan wings folded down the back (Umay's wings): rows of broad feathers from the shoulder blades."""
    J = ctx["J"]
    body = ctx["body"]
    z = J["spine_03"].z + 0.1
    back_y = max((body.matrix_world @ v.co).y for v in body.data.vertices
                 if abs((body.matrix_world @ v.co).z - z) < 0.03) + 0.04
    objs = []
    for sgn in (1, -1):
        root = V((sgn * 0.07, back_y, z))
        # The leading edge of the wing arcs up and out, then sweeps down to the calves.
        arc = [root, root + V((sgn * 0.16, 0.06, 0.16)), root + V((sgn * 0.26, 0.1, 0.1)),
               root + V((sgn * 0.27, 0.13, -0.2))]
        objs.append(G.sweep("bone", arc, [0.03, 0.035, 0.03, 0.02], material, sides=6, flat=0.6, up=V((0, 1, 0))))
        for k in range(feathers):
            f = k / (feathers - 1)
            i = min(int(f * 2.999), 2)
            t = f * 3 - i
            a = arc[i].lerp(arc[i + 1], t)
            ln = span * (0.45 + 0.55 * f)
            d = V((sgn * (0.12 - 0.1 * f), 0.18, -1.0)).normalized()
            pts = [a, a + d * ln * 0.55 + V((0, 0.015, 0)), a + d * ln]
            objs.append(G.sweep("feather", pts, [0.045, 0.06, 0.0], material if f < 0.7 else tip_mat, sides=4,
                                flat=0.12, up=V((sgn, 0, 0))))
    return part(ctx, G.join(name, objs), bone="spine_03")


def cap_lathe(ctx, name, prof, material, depth=0.075, extra=(0.018, 0.02), lean=-4, sides=20):
    c, rx, ry, top = hat_frame(ctx, depth)
    ob = G.lathe(name, prof, material, sides=sides, center=c, scale=(rx + extra[0], ry + extra[1], 1.0))
    G.rotate_about(ob, c, "X", lean)
    return ob, c, rx, ry


# ============================================================== heroes

def build_alp(ctx):
    """Alp Er Tunga, king of the Saka: the tall pointed cap and gold of the Issyk 'Golden Man', a red kaftan,
    bronze lamellar, a round felt shield and a long straight sword."""
    J = ctx["J"]
    gold = mat("gold", GOLD)
    red = cloth("alp_kaftan", (0.42, 0.06, 0.05), trim=(0.75, 0.55, 0.18))
    trousers(ctx, cloth("alp_trousers", (0.13, 0.11, 0.1), seed=5))
    boots(ctx, mat("boots", DARK_LEATHER))
    kaftan(ctx, "kaftan", red)
    shell(ctx, "lamellar", TORSO, lambda c: 0.032 + 0.01 * max(0.0, 1.35 - c.z),
          lamellar("alp_lamellar", (0.55, 0.38, 0.18), rows=12, cols=30), thr=0.55,
          keep=lambda c: J["pelvis"].z - 0.04 < c.z < J["neck_01"].z - 0.035 and abs(c.x) < 0.2,
          uv=lambda o: cyl_uv(o, V((0, 0.02, 0)), ru=1, rv=1.6, z0=1.0))
    robe_skirt(ctx, "skirt", red, J["calf_l"].z - 0.03, slit=0.45)
    belt(ctx, "alp_belt", mat("belt", DARK_LEATHER), J["pelvis"].z + 0.04, 0.165, 0.125, w=0.055, cy=0.005,
         plaques=7, plaque_mat=gold)
    neck_ring(ctx, "alp_torc", gold, r=0.068, thick=0.011)
    pauldron(ctx, "alp_pauldron_l", "l", mat("bronze", BRONZE), 1.0)
    pauldron(ctx, "alp_pauldron_r", "r", mat("bronze2", BRONZE), 1.0)
    shell(ctx, "bracers", ["lowerarm_l", "lowerarm_r"], 0.022, mat("bracer", LEATHER), thr=0.6)
    # The tall pointed Saka cap with gold plaques and a gold band.
    prof = [(1.0, 0.0), (1.02, 0.035), (0.98, 0.08), (0.85, 0.15), (0.62, 0.22), (0.4, 0.29), (0.2, 0.35),
            (0.07, 0.4), (0.0, 0.43)]
    cap, c, rx, ry = cap_lathe(ctx, "alp_cap", prof, cloth("alp_felt", (0.08, 0.07, 0.07), seed=7, weave=32))
    band = G.lathe("alp_band", [(1.04, 0.0), (1.05, 0.02), (1.04, 0.04)], gold, sides=20, center=c,
                   scale=(rx + 0.02, ry + 0.022, 1.0), cap_top=False, cap_bottom=False)
    plaques = []
    for k in range(9):
        for row, z in enumerate((0.1, 0.18, 0.26)):
            if row == 2 and k % 2:
                continue
            a = 2 * math.pi * k / 9 + (0.35 if row == 1 else 0.0)
            hi_ = [p for p in prof if p[1] >= z][0]
            lo_ = [p for p in prof if p[1] <= z][-1]
            rr = lo_[0] + (hi_[0] - lo_[0]) * ((z - lo_[1]) / max(hi_[1] - lo_[1], 1e-4)) + 0.05
            p = c + V((math.sin(a) * (rx + 0.018) * rr, -math.cos(a) * (ry + 0.02) * rr, z))
            plaques.append(G.box("pl", p, (0.026, 0.005, 0.036), gold, rot=(0, 0, math.degrees(a)), bevel=0.003))
    part(ctx, G.join("alp_hat", [cap, band] + plaques), bone="head")
    # Sword: a long straight double-edged blade with a gold pommel, held forward out of the right fist.
    g = hand_grip(ctx, "r")
    fwd = V((0, -1, 0))
    steel = mat("steel", ((0.75, 0.76, 0.78), 0.25, 1.0))
    blade = G.sweep("blade", [g + fwd * 0.12, g + fwd * 0.5, g + fwd * 0.88, g + fwd * 0.96],
                    [0.028, 0.026, 0.02, 0.0], steel, sides=4, flat=0.18, up=V((1, 0, 0)), smooth=False)
    guard = G.box("guard", g + fwd * 0.1, (0.17, 0.025, 0.03), gold, bevel=0.006)
    grip = G.sweep("grip", [g - fwd * 0.07, g + fwd * 0.09], [0.017, 0.017], mat("grip", DARK_LEATHER), sides=8)
    pommel = G.sphere("pommel", g - fwd * 0.09, 0.026, gold, seg=10, rings=6)
    part(ctx, G.join("alp_sword", [blade, guard, grip, pommel]), bone="hand_r")
    round_shield(ctx, "alp_shield", "l", cloth("alp_shield_felt", (0.35, 0.05, 0.05), seed=9, weave=24),
                 gold, gold, radius=0.27)


def build_asena(ctx):
    """Asena, the grey she-wolf of the Ashina: a woman of the wolf, in a grey wolf-pelt hood and mantle over
    dark leather lamellar, with steel claws."""
    J = ctx["J"]
    pelt = fur("asena_pelt", (0.32, 0.32, 0.33), (0.72, 0.72, 0.74), seed=21)
    leather = lamellar("asena_lamellar", (0.2, 0.15, 0.12), rows=16, cols=36, seed=4, rough=0.7, metal=0.1)
    trousers(ctx, cloth("asena_trousers", (0.16, 0.15, 0.16), seed=6))
    boots(ctx, mat("boots", DARK_LEATHER), below_knee=0.06)
    kaftan(ctx, "tunic", cloth("asena_tunic", (0.22, 0.25, 0.3), seed=8, trim=(0.6, 0.6, 0.62)), sleeves=True)
    shell(ctx, "lamellar", TORSO, lambda c: 0.026, leather, thr=0.55,
          keep=lambda c: J["pelvis"].z - 0.05 < c.z < J["neck_01"].z - 0.06 and abs(c.x) < 0.19,
          uv=lambda o: cyl_uv(o, V((0, 0.02, 0)), ru=1, rv=1.8, z0=1.0))
    robe_skirt(ctx, "skirt", cloth("asena_skirt", (0.22, 0.25, 0.3), seed=8), J["thigh_l"].z - 0.32, r_hem=0.27,
               slit=0.7, flare=0.15)
    belt(ctx, "asena_belt", mat("belt", DARK_LEATHER), J["pelvis"].z + 0.03, 0.155, 0.115, w=0.045, cy=0.005,
         plaques=5, plaque_mat=mat("silver", ((0.8, 0.8, 0.82), 0.3, 1.0)))
    # Wolf hood: the pelt over the skull with the ears up and the muzzle over the brow.
    top = ctx["top"]
    shell(ctx, "hood", ["head", "neck_01"], lambda c: 0.022 + 0.02 * max(0.0, c.z - (top - 0.1)) * 5, pelt, thr=0.5,
          keep=lambda c: (c.z > top - 0.115 and c.y > ctx["head_min"].y + 0.035) or (c.y > -0.0 and c.z > top - 0.3),
          uv=lambda o: cyl_uv(o, V((0, -0.05, 0)), ru=3, rv=5))
    c, rx, ry, _ = hat_frame(ctx, 0.04)
    ears, muzzle = [], []
    for sgn in (1, -1):
        b = c + V((sgn * rx * 0.62, 0.01, 0.01))
        ears.append(G.sweep("ear", [b, b + V((sgn * 0.02, 0.01, 0.05)), b + V((sgn * 0.03, 0.015, 0.1))],
                            [0.035, 0.025, 0.0], pelt, sides=6, flat=0.4, up=V((0, 1, 0))))
    m0 = c + V((0, -ry - 0.005, 0.0))
    muzzle.append(G.sweep("muzzle", [c + V((0, -ry * 0.4, 0.05)), m0 + V((0, -0.02, -0.01)),
                                     m0 + V((0, -0.08, -0.04))], [0.06, 0.045, 0.02], pelt, sides=8, flat=0.7))
    teeth = []
    for k in range(-2, 3):
        teeth.append(G.sweep("fang", [m0 + V((k * 0.012, -0.05, -0.05)), m0 + V((k * 0.012, -0.05, -0.075))],
                             [0.004, 0.0], mat("fang", BONE), sides=4))
    part(ctx, G.join("asena_wolfhead", ears + muzzle + teeth), bone="head")
    cloak(ctx, "mantle", pelt, J["calf_l"].z + 0.05, width_top=0.42, width_hem=0.55, ragged=0.08, collar=1.0)
    steel = mat("claw_steel", ((0.78, 0.79, 0.82), 0.2, 1.0))
    claws(ctx, "l", steel)
    claws(ctx, "r", steel)
    shell(ctx, "gloves", ["lowerarm_l", "lowerarm_r", "hand_l", "hand_r"], 0.012, mat("glove", DARK_LEATHER),
          thr=0.5, keep=lambda c: True)


def build_mergen(ctx):
    """Mergen, Altai god of the hunt and of wisdom: a hunter's green kaftan, a fur-trimmed börk, a Turkic
    composite bow and a quiver of arrows that never miss."""
    J = ctx["J"]
    green = cloth("mergen_kaftan", (0.16, 0.26, 0.13), seed=12, trim=(0.7, 0.55, 0.25))
    trousers(ctx, cloth("mergen_trousers", (0.2, 0.16, 0.11), seed=13))
    boots(ctx, mat("boots", LEATHER), below_knee=0.06)
    kaftan(ctx, "kaftan", green)
    robe_skirt(ctx, "skirt", green, J["calf_l"].z + 0.05, slit=0.55, flare=0.2)
    belt(ctx, "mergen_belt", mat("belt", DARK_LEATHER), J["pelvis"].z + 0.04, 0.16, 0.12, w=0.045, cy=0.005,
         plaques=5, plaque_mat=mat("bronze", BRONZE))
    shell(ctx, "bracer", ["lowerarm_l"], 0.02, mat("bracer", LEATHER), thr=0.6)
    fur_m = fur("mergen_fur", (0.28, 0.18, 0.1), (0.55, 0.42, 0.28), seed=14)
    # Börk: a rounded felt crown over a thick fur brim.
    cap, c, rx, ry = cap_lathe(ctx, "mergen_crown", [(0.95, 0.03), (1.0, 0.07), (0.92, 0.12), (0.7, 0.17),
                                                       (0.35, 0.2), (0.0, 0.21)],
                               cloth("mergen_felt", (0.15, 0.3, 0.12), seed=15, weave=32), depth=0.07)
    brim = G.lathe("mergen_brim", [(0.98, -0.01), (1.12, 0.0), (1.18, 0.04), (1.12, 0.08), (0.98, 0.085)], fur_m,
                   sides=20, center=c, scale=(rx + 0.012, ry + 0.014, 1.0), cap_top=False, cap_bottom=False)
    feather = G.sweep("feather", [c + V((0.05, 0.06, 0.12)), c + V((0.08, 0.1, 0.26)), c + V((0.1, 0.16, 0.36))],
                      [0.012, 0.018, 0.0], mat("feather", ((0.85, 0.82, 0.75), 0.8, 0.0)), sides=4, flat=0.15,
                      up=V((1, 0, 0)))
    part(ctx, G.join("mergen_bork", [cap, brim, feather]), bone="head")
    cloak(ctx, "cape", fur_m, J["thigh_l"].z - 0.15, width_top=0.38, width_hem=0.46, rows=4, collar=0.9)
    bow(ctx, "mergen_bow", mat("bow_wood", ((0.42, 0.24, 0.1), 0.55, 0.0)), mat("bow_horn", BONE),
        mat("string", ((0.8, 0.75, 0.6), 0.8, 0.0)))
    quiver(ctx, "mergen_quiver", mat("quiver", LEATHER), mat("arrow", WOOD), mat("fletch", ((0.85, 0.85, 0.8), 0.9, 0)))


def build_umay(ctx):
    """Umay, mother goddess of the hearth and of newborns: a white robe with gold, a tall headdress, swan wings
    and a staff crowned with a sun disc."""
    J = ctx["J"]
    white = cloth("umay_robe", (0.86, 0.83, 0.76), seed=31, trim=(0.78, 0.58, 0.2), trim_w=0.08)
    gold = mat("gold", GOLD)
    kaftan(ctx, "robe", white, z_min=-0.15)
    robe_skirt(ctx, "skirt", white, 0.06, r_hem=0.36, flare=0.2, rows=8)
    boots(ctx, mat("boots", ((0.7, 0.62, 0.5), 0.7, 0.0)), below_knee=0.25)
    belt(ctx, "umay_belt", gold, J["pelvis"].z + 0.06, 0.15, 0.115, w=0.05, cy=0.005, plaques=7, plaque_mat=gold)
    neck_ring(ctx, "umay_necklace", gold, r=0.07, thick=0.008)
    # Tall headdress (saukele) with a gold front and pendants.
    prof = [(1.0, 0.0), (1.03, 0.04), (0.95, 0.12), (0.8, 0.22), (0.6, 0.32), (0.4, 0.38), (0.0, 0.4)]
    hd, c, rx, ry = cap_lathe(ctx, "umay_headdress", prof, cloth("umay_hd", (0.85, 0.82, 0.78), seed=32), lean=-6)
    band = G.lathe("umay_band", [(1.04, 0.0), (1.06, 0.03), (1.04, 0.06)], gold, sides=20, center=c,
                   scale=(rx + 0.02, ry + 0.022, 1.0), cap_top=False, cap_bottom=False)
    objs = [hd, band]
    for k in (-3, -2, -1, 1, 2, 3):
        a = math.radians(55 + 12 * abs(k)) * (1 if k > 0 else -1)
        p = c + V((math.sin(a) * (rx + 0.025), -math.cos(a) * (ry + 0.025), -0.005))
        objs.append(G.sweep("pend", [p, p + V((0, 0, -0.09))], [0.003, 0.003], gold, sides=4))
        objs.append(G.sphere("bead", p + V((0, 0, -0.095)), 0.008, mat("pearl", ((0.95, 0.93, 0.88), 0.2, 0.0)),
                             seg=6, rings=4))
    disc = G.lathe("umay_disc", [(0.0, 0.0), (0.06, 0.0), (0.06, 0.006), (0.0, 0.008)], gold, sides=16,
                   center=c + V((0, -ry - 0.035, 0.12)), rot=(90, 0, 0))
    objs.append(disc)
    part(ctx, G.join("umay_head", objs), bone="head")
    wings(ctx, "umay_wings", mat("feather", ((0.93, 0.92, 0.88), 0.85, 0.0)),
          mat("feather_tip", ((0.75, 0.62, 0.35), 0.7, 0.3)))

    def sun(top, up):
        ring = G.lathe("sun", [(0.07, -0.01), (0.1, 0.0), (0.07, 0.01)], gold, sides=20, center=top + up * 0.08,
                       rot=(90, 0, 0), cap_top=False, cap_bottom=False)
        core = G.sphere("core", top + up * 0.08, 0.05, flat("sunlight", (1.0, 0.85, 0.5), emit=(1.0, 0.8, 0.45),
                                                            strength=4.0), seg=12, rings=8)
        rays = []
        for k in range(8):
            a = 2 * math.pi * k / 8
            d = V((math.cos(a), 0, math.sin(a)))
            rays.append(G.sweep("ray", [top + up * 0.08 + d * 0.1, top + up * 0.08 + d * 0.13], [0.012, 0.0], gold,
                                sides=4, flat=0.3))
        return [ring, core] + rays
    staff(ctx, "umay_staff", mat("staff_wood", ((0.82, 0.74, 0.6), 0.6, 0.0)), sun)


def build_tepegoz(ctx):
    """Tepegöz, the one-eyed giant of the Book of Dede Korkut: a shepherd's son grown huge, in fleece and hide,
    a crude leather mask with one great eye on his brow, and a club cut from a tree."""
    J = ctx["J"]
    top = ctx["top"]
    hide_m = mat("hide", ((0.33, 0.24, 0.16), 0.85, 0.0))
    fleece = fur("tepegoz_fleece", (0.55, 0.5, 0.42), (0.82, 0.78, 0.7), seed=41)
    shell(ctx, "loin", ["pelvis", "thigh_l", "thigh_r"], 0.015, hide_m, thr=0.5,
          keep=lambda c: J["pelvis"].z - 0.25 < c.z < J["pelvis"].z + 0.08, uv=body_uv)
    robe_skirt(ctx, "kilt", fleece, J["thigh_l"].z - 0.33, r_top=0.26, r_hem=0.33, slit=0.0, flare=0.1, ragged=0.07)
    shell(ctx, "mantle", ["spine_03", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r"], 0.035, fleece,
          thr=0.5, keep=lambda c: c.z > J["spine_03"].z + 0.06 and (c.y > -0.02 or abs(c.x) > 0.14),
          uv=lambda o: cyl_uv(o, V((0, 0.02, 0)), ru=3, rv=4))
    belt(ctx, "tepegoz_rope", mat("rope", ((0.45, 0.36, 0.22), 0.9, 0.0)), J["pelvis"].z + 0.07, 0.2, 0.15, w=0.04,
         cy=0.01)
    shell(ctx, "wraps", ["calf_l", "calf_r"] + FEET, 0.012, hide_m, thr=0.4, keep=lambda c: c.z < J["calf_l"].z - 0.08,
          uv=body_uv)
    shell(ctx, "bracers", ["lowerarm_l", "lowerarm_r"], 0.02, hide_m, thr=0.6)
    # Leather mask over the upper face (his true eyes are long blind) and the great eye on his brow.
    eyes_z = J["head"].z + 0.06
    shell(ctx, "mask", ["head"], 0.012, mat("mask", ((0.2, 0.13, 0.08), 0.75, 0.0)), thr=0.5,
          keep=lambda c: eyes_z - 0.04 < c.z < eyes_z + 0.035 and c.y < -0.03,
          uv=lambda o: cyl_uv(o, V((0, -0.05, 0)), ru=3, rv=6))
    c, rx, ry, _ = hat_frame(ctx, 0.06)
    eye_c = c + V((0, -ry + 0.01, 0.0))
    sclera = G.sphere("sclera", eye_c, 0.042, mat("sclera", ((0.9, 0.86, 0.78), 0.2, 0.0)), seg=16, rings=10)
    iris = G.sphere("iris", eye_c + V((0, -0.033, 0)), 0.022, flat("iris", (0.55, 0.3, 0.05), 0.3,
                                                                   emit=(0.9, 0.5, 0.1), strength=1.5),
                    seg=12, rings=6, scale=(1, 0.4, 1))
    pupil = G.sphere("pupil", eye_c + V((0, -0.041, 0)), 0.011, mat("pupil", ((0.02, 0.02, 0.02), 0.2, 0.0)),
                     seg=10, rings=6, scale=(1, 0.3, 1))
    lid = G.lathe("lid", [(0.046, -0.01), (0.05, 0.0), (0.046, 0.01)], mat("lid", ((0.42, 0.3, 0.2), 0.7, 0.0)),
                  sides=16, center=eye_c + V((0, -0.006, 0)), rot=(90, 0, 0), cap_top=False, cap_bottom=False)
    brow = G.sweep("brow", [eye_c + V((-0.06, 0.0, 0.04)), eye_c + V((0, -0.025, 0.06)),
                            eye_c + V((0.06, 0.0, 0.04))], [0.015, 0.022, 0.015], mat("browskin",
                                                                                     ((0.4, 0.28, 0.18), 0.8, 0)))
    part(ctx, G.join("tepegoz_eye", [sclera, iris, pupil, lid, brow]), bone="head")
    # Club: a tree limb, thick at the head, with knots.
    rig = ctx["rig"]
    g = hand_grip(ctx, "r")
    d = anim.held(rig, anim.idle_pose(rig, "tank"), "hand_r", (0.0, -0.35, 1.0))
    pts = [g - d * 0.12, g + d * 0.2, g + d * 0.5, g + d * 0.78, g + d * 0.95]
    club = G.sweep("club", pts, [0.03, 0.035, 0.055, 0.085, 0.0], mat("club", ((0.3, 0.2, 0.12), 0.9, 0.0)),
                   sides=8)
    knots = [G.sphere("knot", g + d * (0.4 + 0.12 * k) + V(((k % 2) * 0.05 - 0.025, 0.02 * k - 0.03, 0)),
                      0.03, mat("knot", ((0.25, 0.17, 0.1), 0.9, 0.0)), seg=6, rings=4) for k in range(4)]
    part(ctx, G.join("tepegoz_club", [club] + knots), bone="hand_r")


def build_albasti(ctx):
    """Albastı, the red night spirit: pale, with long red hair, a torn dark shroud and long black claws.
    Barefoot, as spirits are."""
    J = ctx["J"]
    shroud = cloth("albasti_shroud", (0.12, 0.05, 0.06), seed=51, weave=48)
    kaftan(ctx, "dress", shroud, z_min=-0.15, offset=0.009)
    robe_skirt(ctx, "skirt", shroud, 0.2, flare=0.3, ragged=0.12, rows=7)
    cloak(ctx, "veil", cloth("albasti_veil", (0.25, 0.06, 0.06), seed=52), 0.35, width_top=0.36, width_hem=0.6,
          ragged=0.15)
    belt(ctx, "albasti_cord", mat("cord", ((0.35, 0.08, 0.06), 0.8, 0.0)), J["pelvis"].z + 0.07, 0.14, 0.105,
         w=0.02, cy=0.005)
    black = mat("claw", ((0.04, 0.03, 0.03), 0.3, 0.2))
    claws(ctx, "l", black, length=0.11)
    claws(ctx, "r", black, length=0.11)


def build_sulmus(ctx):
    """Şulmus, Erlik's tempters: a horned demon with ash-violet skin and glowing eyes, in a ragged black robe,
    hurling curse bolts from a caged orb."""
    J = ctx["J"]
    black = cloth("sulmus_robe", (0.06, 0.05, 0.07), seed=61, trim=(0.35, 0.12, 0.45), trim_w=0.05)
    trousers(ctx, cloth("sulmus_trousers", (0.08, 0.07, 0.08), seed=62))
    boots(ctx, mat("boots", ((0.06, 0.05, 0.06), 0.6, 0.0)), below_knee=0.06)
    kaftan(ctx, "robe", black)
    robe_skirt(ctx, "skirt", black, J["calf_l"].z - 0.1, slit=0.5, flare=0.3, ragged=0.1)
    cloak(ctx, "cloak", cloth("sulmus_cloak", (0.08, 0.05, 0.1), seed=63), 0.18, ragged=0.14, collar=0.0)
    horn = mat("horn", ((0.12, 0.08, 0.07), 0.45, 0.0))
    horn_pair(ctx, "sulmus_horns", horn, path=((0.06, 0.03, 0.03), (0.1, 0.07, 0.08), (0.09, 0.12, 0.13),
                                               (0.05, 0.16, 0.15)), r0=0.024)
    shell(ctx, "bracers", ["lowerarm_l", "lowerarm_r"], 0.02, mat("bracer", ((0.12, 0.08, 0.12), 0.5, 0.4)), thr=0.6)
    belt(ctx, "sulmus_belt", mat("belt", DARK_LEATHER), J["pelvis"].z + 0.04, 0.16, 0.12, w=0.045, cy=0.005,
         plaques=3, plaque_mat=flat("rune", (0.3, 0.1, 0.4), 0.4, emit=(0.5, 0.15, 0.8), strength=1.2))
    g = hand_grip(ctx, "r")
    orb_c = g + V((0, -0.06, 0.07))
    glow = flat("curse", (0.55, 0.2, 0.85), emit=(0.65, 0.25, 1.0), strength=6.0)
    orb = G.sphere("orb", orb_c, 0.055, glow, seg=12, rings=8)
    cage = [G.sweep("cage", [orb_c + V((math.cos(a) * 0.02, math.sin(a) * 0.02, -0.07)),
                             orb_c + V((math.cos(a) * 0.075, math.sin(a) * 0.075, 0.0)),
                             orb_c + V((math.cos(a) * 0.03, math.sin(a) * 0.03, 0.075))],
                    [0.006, 0.006, 0.0], horn, sides=4) for a in [2 * math.pi * k / 5 for k in range(5)]]
    part(ctx, G.join("sulmus_orb", [orb] + cage), bone="hand_r")


def build_erlik(ctx):
    """Erlik, lord of Tamu and keeper of the dead: huge, black-bearded, with bull horns and an iron crown, a
    black and blood-red robe with a bear-fur mantle, and a staff of black fire."""
    J = ctx["J"]
    robe = cloth("erlik_robe", (0.07, 0.05, 0.05), seed=71, trim=(0.5, 0.06, 0.05), trim_w=0.1)
    iron = mat("iron", ((0.22, 0.22, 0.24), 0.5, 1.0))
    bearfur = fur("erlik_fur", (0.08, 0.06, 0.05), (0.25, 0.18, 0.13), seed=72)
    kaftan(ctx, "robe", robe, z_min=-0.15)
    robe_skirt(ctx, "skirt", robe, 0.08, r_top=0.23, r_hem=0.38, flare=0.25, rows=8)
    boots(ctx, mat("boots", ((0.05, 0.04, 0.04), 0.6, 0.0)), below_knee=0.2)
    shell(ctx, "mantle", ["spine_03", "clavicle_l", "clavicle_r", "upperarm_l", "upperarm_r"],
          lambda c: 0.05 + 0.02 * max(0.0, c.z - 1.4) * 5, bearfur, thr=0.45,
          keep=lambda c: c.z > J["spine_03"].z + 0.03, uv=lambda o: cyl_uv(o, V((0, 0.02, 0)), ru=3, rv=4))
    belt(ctx, "erlik_belt", iron, J["pelvis"].z + 0.05, 0.18, 0.13, w=0.07, cy=0.01, plaques=5,
         plaque_mat=mat("skull", BONE))
    shell(ctx, "bracers", ["lowerarm_l", "lowerarm_r"], 0.024, iron, thr=0.6)
    beard(ctx, "beard", fur("erlik_beard", (0.07, 0.055, 0.045), (0.2, 0.15, 0.11), seed=73), length=0.14)
    horn_pair(ctx, "erlik_horns", mat("horn", ((0.16, 0.12, 0.09), 0.4, 0.0)),
              path=((0.08, 0.0, 0.0), (0.16, -0.02, 0.04), (0.2, -0.05, 0.12), (0.18, -0.08, 0.2)), r0=0.035)
    # Iron crown of spikes.
    c, rx, ry, _ = hat_frame(ctx, 0.08)
    ring = G.lathe("crown", [(1.0, 0.0), (1.04, 0.02), (1.04, 0.05), (1.0, 0.06)], iron, sides=20, center=c,
                   scale=(rx + 0.012, ry + 0.014, 1.0), cap_top=False, cap_bottom=False)
    spikes = []
    for k in range(9):
        a = 2 * math.pi * k / 9
        p = c + V((math.sin(a) * (rx + 0.016), -math.cos(a) * (ry + 0.018), 0.05))
        spikes.append(G.sweep("spike", [p, p + V((0, 0, 0.07 + 0.04 * (k == 0)))], [0.014, 0.0], iron, sides=4))
    part(ctx, G.join("erlik_crown", [ring] + spikes), bone="head")

    def black_fire(top, up):
        fire = flat("blackfire", (0.25, 0.02, 0.02), 0.4, emit=(0.9, 0.15, 0.05), strength=5.0)
        skull = G.sphere("skull", top + up * 0.06, 0.06, mat("skullbone", BONE), seg=10, rings=8,
                         scale=(0.9, 1.0, 1.0))
        flames = [G.sweep("flame", [top + up * 0.1 + V((math.cos(a) * 0.03, math.sin(a) * 0.03, 0)),
                                    top + up * 0.2 + V((math.cos(a) * 0.05, math.sin(a) * 0.05, 0)),
                                    top + up * (0.3 + 0.05 * (k % 2))], [0.03, 0.02, 0.0], fire, sides=5)
                  for k, a in enumerate([2 * math.pi * k / 5 for k in range(5)])]
        return [skull] + flames
    staff(ctx, "erlik_staff", mat("staff", ((0.1, 0.08, 0.07), 0.6, 0.0)), black_fire, length=1.9)


HEROES = {
    "alp": dict(key="alp", male=True, skin="young_asian_male", hair="short02", eyebrows="eyebrow010",
                hair_tint=(0.25, 0.2, 0.18, 1), skin_tint=(1.0, 0.93, 0.85, 1),
                phenotype={"gender": 1.0, "muscle": 0.85, "weight": 0.6, "height": 0.62, "age": 0.5,
                           "race": {"asian": 0.65, "caucasian": 0.35, "african": 0.0}},
                build=build_alp, kit="tank"),
    "asena": dict(key="asena", male=False, skin="young_asian_female", hair="", eyebrows="eyebrow006",
                  eye_color="grey", skin_tint=(1.0, 0.95, 0.9, 1), hair_tint=(0.4, 0.38, 0.38, 1),
                  phenotype={"gender": 0.0, "muscle": 0.7, "weight": 0.45, "height": 0.6, "age": 0.45,
                             "race": {"asian": 0.6, "caucasian": 0.4, "african": 0.0}},
                  build=build_asena, kit="wolf"),
    "mergen": dict(key="mergen", male=True, skin="young_asian_male", hair="short01", eyebrows="eyebrow002",
                   hair_tint=(0.2, 0.15, 0.12, 1), skin_tint=(1.0, 0.9, 0.8, 1),
                   phenotype={"gender": 1.0, "muscle": 0.65, "weight": 0.4, "height": 0.55, "age": 0.45,
                              "race": {"asian": 0.75, "caucasian": 0.25, "african": 0.0}},
                   build=build_mergen, kit="archer"),
    "umay": dict(key="umay", male=False, skin="young_asian_female", hair="braid01", eyebrows="eyebrow009",
                 hair_tint=(0.18, 0.13, 0.1, 1), skin_tint=(1.0, 0.96, 0.92, 1),
                 phenotype={"gender": 0.0, "muscle": 0.45, "weight": 0.45, "height": 0.55, "age": 0.55,
                            "race": {"asian": 0.6, "caucasian": 0.4, "african": 0.0}},
                 build=build_umay, kit="healer"),
    "tepegoz": dict(key="tepegoz", male=True, skin="middleage_asian_male", hair="", eyebrows="eyebrow004",
                    skin_tint=(0.95, 0.8, 0.65, 1), hair_tint=(0.2, 0.15, 0.1, 1), proxy="male_muscle_13290",
                    phenotype={"gender": 1.0, "muscle": 1.0, "weight": 0.85, "height": 1.0, "age": 0.6,
                               "race": {"asian": 0.4, "caucasian": 0.6, "african": 0.0}},
                    build=build_tepegoz, kit="tank", height=2.15),
    "albasti": dict(key="albasti", male=False, skin="young_caucasian_female", hair="long01", eyebrows="eyebrow008",
                    hair_tint=(1.0, 0.32, 0.18, 1), skin_tint=(0.95, 0.92, 0.92, 1), eye_color="ice",
                    eye_tint=(1.0, 0.5, 0.5, 1),
                    phenotype={"gender": 0.0, "muscle": 0.4, "weight": 0.25, "height": 0.6, "age": 0.4,
                               "race": {"asian": 0.2, "caucasian": 0.8, "african": 0.0}},
                    build=build_albasti, kit="wolf"),
    "sulmus": dict(key="sulmus", male=True, skin="young_caucasian_male", hair="", eyebrows="eyebrow011",
                   skin_tint=(0.62, 0.55, 0.7, 1), hair_tint=(0.1, 0.08, 0.1, 1), eye_color="ice",
                   eye_tint=(1.0, 0.4, 1.0, 1),
                   phenotype={"gender": 1.0, "muscle": 0.55, "weight": 0.3, "height": 0.6, "age": 0.4,
                              "race": {"asian": 0.4, "caucasian": 0.6, "african": 0.0}},
                   build=build_sulmus, kit="archer", anim="healer"),
    "erlik": dict(key="erlik", male=True, skin="middleage_asian_male", hair="long01", eyebrows="eyebrow012",
                  hair_tint=(0.12, 0.1, 0.09, 1), skin_tint=(0.9, 0.8, 0.75, 1), eye_color="brown",
                  eye_tint=(1.0, 0.6, 0.5, 1),
                  phenotype={"gender": 1.0, "muscle": 0.8, "weight": 0.75, "height": 0.85, "age": 0.7,
                             "race": {"asian": 0.6, "caucasian": 0.4, "african": 0.0}},
                  build=build_erlik, kit="healer", height=2.0),
}


# ============================================================== export and preview

def export(ctx, out_dir):
    rig = ctx["rig"]
    os.makedirs(out_dir, exist_ok=True)
    path = os.path.join(out_dir, ctx["spec"]["key"] + ".glb")
    bpy.ops.object.select_all(action="DESELECT")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=False,
                              export_animation_mode="NLA_TRACKS", export_apply=False, export_yup=True,
                              export_image_format="AUTO", export_morph=False, export_skins=True,
                              export_all_influences=False, export_def_bones=False, export_extras=False,
                              export_force_sampling=True, export_optimize_animation_size=True)
    return path


def tri_count():
    n = 0
    for o in bpy.data.objects:
        if o.type == "MESH":
            n += sum(len(p.vertices) - 2 for p in o.data.polygons)
    return n


def render(ctx, out_dir):
    scn = bpy.context.scene
    scn.render.engine = "BLENDER_EEVEE"
    scn.render.resolution_x, scn.render.resolution_y = 640, 900
    scn.render.film_transparent = False
    world = bpy.data.worlds.new("w")
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs[0].default_value = (0.55, 0.62, 0.7, 1)
    world.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    scn.world = world
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.5
    sun.rotation_euler = (math.radians(50), math.radians(10), math.radians(-35))
    scn.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 50
    scn.collection.objects.link(cam)
    scn.camera = cam
    top = ctx["top"]
    rig = ctx["rig"]
    for tr in rig.animation_data.nla_tracks:
        tr.mute = True
    shots = [("front", 0, V((1.3, -3.6, top * 0.62)), "idle", 1), ("side", 0, V((3.6, -0.6, top * 0.62)), "idle", 1),
             ("run", 0, V((1.8, -3.4, top * 0.6)), "run", 6), ("attack", 0, V((1.8, -3.4, top * 0.6)), "attack", 9),
             ("face", 0, V((0.25, -0.95, top - 0.12)), "idle", 1)]
    for name, _, pos, act, frame in shots:
        rig.animation_data.action = bpy.data.actions.get(ctx["spec"]["key"] + "_" + act)
        anim.bind_slot(rig)
        scn.frame_set(frame)
        cam.location = pos
        look = V((0, 0, top * 0.52)) if name != "face" else V((0, ctx["head_min"].y, top - 0.12))
        cam.rotation_euler = (look - pos).to_track_quat("-Z", "Y").to_euler()
        scn.render.filepath = os.path.join(out_dir, "%s_%s.png" % (ctx["spec"]["key"], name))
        bpy.ops.render.render(write_still=True)
    rig.animation_data.action = None


def main():
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    out = os.path.join(ROOT, "assets", "heroes")
    rdir = None
    keys = []
    i = 0
    while i < len(argv):
        if argv[i] == "--out":
            out = argv[i + 1]; i += 2
        elif argv[i] == "--render":
            rdir = argv[i + 1]; i += 2
        else:
            keys.append(argv[i]); i += 1
    keys = keys or list(HEROES)
    for k in keys:
        spec = HEROES[k]
        ctx = prepare(spec)
        spec["build"](ctx)
        finish_shells(ctx)
        for o in ctx["parts"]:
            if o.type == "MESH" and "orig" in o.data.attributes:
                o.data.attributes.remove(o.data.attributes["orig"])
        if "orig" in ctx["body"].data.attributes:
            ctx["body"].data.attributes.remove(ctx["body"].data.attributes["orig"])
        anim.make_actions(ctx, spec.get("anim", spec["kit"]))
        path = export(ctx, out)
        print("HERO %s tris=%d -> %s (%.1f MB)" % (k, tri_count(), path, os.path.getsize(path) / 1e6))
        if rdir:
            render(ctx, rdir)


main()
