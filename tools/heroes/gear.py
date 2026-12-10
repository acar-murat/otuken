"""Procedural gear for the heroes: swept tubes, lathed shapes, garment shells cut from the body,
and binding to the game_engine skeleton. Blender space: Z up, the hero faces -Y, their left is +X.
"""
import math
import bmesh
import bpy
from mathutils import Matrix, Quaternion, Vector


# ------------------------------------------------------------------ mesh builders

def _obj(name: str, bm: bmesh.types.BMesh, mat=None, smooth=True):
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    if smooth:
        for p in me.polygons:
            p.use_smooth = True
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    if mat:
        me.materials.append(mat)
    return ob


def _frame(t: Vector, up: Vector):
    t = t.normalized()
    if abs(t.dot(up)) > 0.98:
        up = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
    n = (up - t * up.dot(t)).normalized()
    b = t.cross(n)
    return n, b


def sweep(name, pts, radii, mat=None, sides=8, flat=1.0, up=Vector((0, 0, 1)), cap=True, twist=0.0, smooth=True):
    """A tube along pts with a radius per point. flat < 1 squashes the section (blades, limbs, straps)."""
    bm = bmesh.new()
    rings = []
    k = len(pts)
    for i, p in enumerate(pts):
        p = Vector(p)
        t = (Vector(pts[min(i + 1, k - 1)]) - Vector(pts[max(i - 1, 0)]))
        n, b = _frame(t, up)
        r = radii[i]
        ring = []
        for s in range(sides):
            a = 2 * math.pi * s / sides + twist * i / max(k - 1, 1)
            ring.append(bm.verts.new(p + n * math.cos(a) * r + b * math.sin(a) * r * flat))
        rings.append(ring)
    for i in range(k - 1):
        for s in range(sides):
            a, b_, c, d = rings[i][s], rings[i][(s + 1) % sides], rings[i + 1][(s + 1) % sides], rings[i + 1][s]
            bm.faces.new((a, b_, c, d))
    if cap:
        for ring, rev in ((rings[0], True), (rings[-1], False)):
            if max(radii[0 if rev else -1], 0) > 1e-4:
                bm.faces.new(list(reversed(ring)) if rev else ring)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return _obj(name, bm, mat, smooth)


def lathe(name, profile, mat=None, sides=16, center=Vector((0, 0, 0)), rot=None, scale=(1, 1, 1), cap_top=True,
          smooth=True, cap_bottom=True):
    """Revolve a (radius, z) profile around Z, then rotate (Euler degrees) and move to center."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        ring = [bm.verts.new((math.cos(2 * math.pi * s / sides) * r * scale[0],
                              math.sin(2 * math.pi * s / sides) * r * scale[1], z * scale[2])) for s in range(sides)]
        rings.append(ring)
    for i in range(len(rings) - 1):
        for s in range(sides):
            bm.faces.new((rings[i][s], rings[i][(s + 1) % sides], rings[i + 1][(s + 1) % sides], rings[i + 1][s]))
    if cap_bottom and profile[0][0] > 1e-4:
        bm.faces.new(list(reversed(rings[0])))
    if cap_top and profile[-1][0] > 1e-4:
        bm.faces.new(rings[-1])
    bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    m = Matrix.Translation(center)
    if rot:
        m = m @ Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") \
            @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return _obj(name, bm, mat, smooth)


def box(name, center, size, mat=None, rot=None, bevel=0.0):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    bmesh.ops.scale(bm, vec=Vector(size), verts=bm.verts)
    if bevel > 0:
        bmesh.ops.bevel(bm, geom=list(bm.edges), offset=bevel, segments=1, affect="EDGES")
    m = Matrix.Translation(Vector(center))
    if rot:
        m = m @ Matrix.Rotation(math.radians(rot[2]), 4, "Z") @ Matrix.Rotation(math.radians(rot[1]), 4, "Y") \
            @ Matrix.Rotation(math.radians(rot[0]), 4, "X")
    bmesh.ops.transform(bm, matrix=m, verts=bm.verts)
    return _obj(name, bm, mat, smooth=False)


def sphere(name, center, radius, mat=None, seg=12, rings=8, scale=(1, 1, 1)):
    bm = bmesh.new()
    bmesh.ops.create_uvsphere(bm, u_segments=seg, v_segments=rings, radius=radius)
    bmesh.ops.scale(bm, vec=Vector(scale), verts=bm.verts)
    bmesh.ops.translate(bm, vec=Vector(center), verts=bm.verts)
    return _obj(name, bm, mat)


def join(name, objs):
    objs = [o for o in objs if o]
    if not objs:
        return None
    bpy.ops.object.select_all(action="DESELECT")
    for o in objs:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.object.join()
    objs[0].name = name
    return objs[0]


def transform(ob, m: Matrix):
    ob.data.transform(m)
    ob.data.update()
    return ob


def rotate_about(ob, pivot: Vector, axis: str, deg: float):
    m = Matrix.Translation(pivot) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-pivot)
    return transform(ob, m)


# ------------------------------------------------------------------ skeleton binding

def _bind(ob, rig):
    ob.parent = rig
    ob.matrix_parent_inverse = rig.matrix_world.inverted()
    mod = ob.modifiers.new("Armature", "ARMATURE")
    mod.object = rig
    return ob


def rigid(ob, rig, bone: str):
    """Binds every vertex to one bone (armour plates, weapons, hats)."""
    vg = ob.vertex_groups.new(name=bone)
    vg.add(list(range(len(ob.data.vertices))), 1.0, "REPLACE")
    return _bind(ob, rig)


def blended(ob, rig, weight_fn):
    """weight_fn(world_co) -> {bone: weight}; normalized here, at most 4 influences."""
    groups = {}
    for v in ob.data.vertices:
        w = {k: x for k, x in weight_fn(ob.matrix_world @ v.co).items() if x > 1e-3}
        top = sorted(w.items(), key=lambda kv: -kv[1])[:4]
        s = sum(x for _, x in top) or 1.0
        for k, x in top:
            if k not in groups:
                groups[k] = ob.vertex_groups.new(name=k)
            groups[k].add([v.index], x / s, "REPLACE")
    return _bind(ob, rig)


def copy_weights(ob, src, rig):
    """Gives ob the skin weights of the nearest vertex on src (garments that hug the body)."""
    from mathutils.kdtree import KDTree
    kd = KDTree(len(src.data.vertices))
    for v in src.data.vertices:
        kd.insert(src.matrix_world @ v.co, v.index)
    kd.balance()
    names = {g.index: g.name for g in src.vertex_groups}
    def fn(co):
        _, i, _ = kd.find(co)
        return {names[g.group]: g.weight for g in src.data.vertices[i].groups if g.group in names}
    return blended(ob, rig, fn)


# ------------------------------------------------------------------ garment shells

def group_weight(ob, v, names):
    idx = {ob.vertex_groups[n].index for n in names if n in ob.vertex_groups}
    return sum(g.weight for g in v.groups if g.group in idx)


def shell(name, body, rig, groups, offset, mat, thr=0.5, keep=None, hide=None, smooth=True, relax=None, relax_iter=12):
    """A garment cut from the body mesh: the vertices that belong to `groups` (weight sum >= thr) and pass
    `keep(co)`, pushed out along the normal by `offset` (a number or a function of the position). Keeps the body's
    weights, so it bends exactly with the skin. Records which body faces it covers in `hide` (a set) so they can be
    removed afterwards."""
    me = body.data
    sel = set()
    for v in me.vertices:
        co = body.matrix_world @ v.co
        if group_weight(body, v, groups) >= thr and (keep is None or keep(co)):
            sel.add(v.index)
    ob = body.copy()
    ob.data = body.data.copy()
    ob.name = name
    for m in list(ob.modifiers):
        if m.type != "ARMATURE":
            ob.modifiers.remove(m)
    bpy.context.scene.collection.objects.link(ob)
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.verts.ensure_lookup_table()
    bm.normal_update()
    if relax:
        # Smooth away small shapes (toes, fingers) before pushing out, e.g. to make a boot from a foot.
        rv = [v for v in bm.verts if v.index in sel and relax(body.matrix_world @ v.co)]
        for _ in range(relax_iter):
            bmesh.ops.smooth_vert(bm, verts=rv, factor=0.6, use_axis_x=True, use_axis_y=True, use_axis_z=True)
        bm.normal_update()
    for v in bm.verts:
        if v.index in sel:
            co = body.matrix_world @ v.co
            d = offset(co) if callable(offset) else offset
            v.co = v.co + v.normal * d
    # Faces survive only when every vertex is selected.
    kill = [f for f in bm.faces if not all(v.index in sel for v in f.verts)]
    bmesh.ops.delete(bm, geom=kill, context="FACES_ONLY")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()
    ob.data.materials.clear()
    ob.data.materials.append(mat)
    for p in ob.data.polygons:
        p.use_smooth = smooth
    if hide is not None:
        # Hide body faces well inside the garment (one ring in from its edge, so no gap shows at the hem).
        inner = set()
        bm2 = bmesh.new()
        bm2.from_mesh(me)
        bm2.verts.ensure_lookup_table()
        for v in bm2.verts:
            if v.index in sel and all(e.other_vert(v).index in sel for e in v.link_edges):
                inner.add(v.index)
        for f in bm2.faces:
            if all(v.index in inner for v in f.verts):
                hide.add(f.index)
        bm2.free()
    return ob


def delete_faces(ob, faces: set):
    if not faces:
        return
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in faces], context="FACES_ONLY")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bm.to_mesh(ob.data)
    bm.free()


def skirt(name, rig, top_z, hem_z, r_top, r_hem, mat, center=Vector((0, 0, 0)), sides=20, rows=6, depth=0.8,
          front_open=0.0, flare_back=0.0, legs=("thigh_l", "thigh_r"), calves=("calf_l", "calf_r")):
    """A robe or kaftan skirt from the waist down: a flared tube weighted to the pelvis at the top and to the
    thighs (and a little to the calves) towards the hem, by side. front_open (radians) leaves a slit at the front."""
    bm = bmesh.new()
    rings = []
    for j in range(rows + 1):
        f = j / rows
        z = top_z + (hem_z - top_z) * f
        r = r_top + (r_hem - r_top) * (f ** 0.8)
        ring = []
        for s in range(sides + (1 if front_open > 0 else 0)):
            if front_open > 0:
                a = -math.pi / 2 + front_open / 2 + (2 * math.pi - front_open) * s / sides
            else:
                a = 2 * math.pi * s / sides
            back = max(0.0, math.sin(a))  # +Y is the back
            rr = r * (1 + flare_back * back * f)
            ring.append(bm.verts.new(center + Vector((math.cos(a) * rr, math.sin(a) * rr * depth, z))))
        rings.append(ring)
    n = len(rings[0])
    for j in range(rows):
        for s in range(n - 1 if front_open > 0 else n):
            bm.faces.new((rings[j][s], rings[j][(s + 1) % n], rings[j + 1][(s + 1) % n], rings[j + 1][s]))
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    ob = _obj(name, bm, mat)
    span = top_z - hem_z
    def fn(co):
        f = max(0.0, min(1.0, (top_z - co.z) / span))
        side = co.x - center.x
        s = max(0.0, min(1.0, abs(side) / (r_hem * 0.55)))
        leg = 0 if side > 0 else 1
        w_leg = min(1.0, f * 1.6) * (0.35 + 0.65 * s)
        w_calf = max(0.0, f - 0.7) * 1.2 * s
        return {"pelvis": 1.0 - w_leg, legs[leg]: w_leg - w_calf * 0.5, calves[leg]: w_calf * 0.5}
    blended(ob, rig, fn)
    return ob
