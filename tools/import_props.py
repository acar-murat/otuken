"""Import the CC0 prop sources (SourceAssets/Props) into /Game/Otuken/Props and fill the model library.

Runs inside the Unreal Editor (Python Editor Script Plugin), headless:
  UnrealEditor-Cmd.exe Otuken.uproject -run=pythonscript -script="tools/import_props.py" -unattended -nullrhi

Safe to run again: existing assets are reimported in place and the library is updated, not duplicated.
Keys the library has no mesh for (Yurt, Hut, Horse, Cow, tug flags, kits, walls) stay placeholders in the builder.
Licences: THIRD_PARTY.md.
"""
import os

import unreal

PROJECT = unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir())
SOURCE = os.path.join(PROJECT, "SourceAssets", "Props")
DEST = "/Game/Otuken/Props"
LIBRARY = "/Game/Otuken/DA_OtukenModels"

# prop key -> (Poly Haven asset id, collides)
PROPS = {
    "Rock": ("boulder_01", True),
    "Balbal": ("rock_09", True),
    "Stele": ("stone_01", True),
    "Birch": ("island_tree_02", True),
    "Larch": ("searsia_lucida", True),
    "Bush": ("shrub_02", False),
    "Grass": ("grass_medium_01", False),
    "Crates": ("wooden_crate_02", True),
    "Forge": ("stone_fire_pit", True),
    "Stump": ("dead_tree_trunk", True),
    "Torch": ("wooden_lantern_01", False),
}
# material name -> ambientCG id (wall surfaces; the builder's wall boxes can use them)
TEXTURES = {"M_WallTall": "Rock030", "M_WallLow": "Bricks097"}

assets = unreal.EditorAssetLibrary
tools = unreal.AssetToolsHelpers.get_asset_tools()


def log(msg):
    unreal.log("[import_props] " + msg)


def import_files(files, dest):
    tasks = []
    for f in files:
        t = unreal.AssetImportTask()
        t.filename = f
        t.destination_path = dest
        t.automated = True
        t.replace_existing = True
        t.save = True
        tasks.append(t)
    tools.import_asset_tasks(tasks)
    out = []
    for t in tasks:
        out += [p for p in t.imported_object_paths]
    return out


def largest_mesh(paths):
    """The glTF may bring several LOD or part meshes: keep the one with most triangles (LOD0)."""
    best, best_tris = None, -1
    for p in paths:
        a = assets.load_asset(p)
        if isinstance(a, unreal.StaticMesh):
            tris = a.get_num_triangles(0)
            if tris > best_tris:
                best, best_tris = a, tris
    return best


def set_collision(mesh, collide):
    # The subsystem has no instance under -run=pythonscript; the static library does the same work.
    sub = unreal.get_editor_subsystem(unreal.StaticMeshEditorSubsystem) or unreal.EditorStaticMeshLibrary
    sub.remove_collisions(mesh)
    if collide:
        # Simple convex hull: cheap and close enough for cover and trees.
        sub.set_convex_decomposition_collisions(mesh, 1, 8, 100000)
        body = mesh.get_editor_property("body_setup")
        if body:
            body.set_editor_property("collision_trace_flag", unreal.CollisionTraceFlag.CTF_USE_DEFAULT)
    assets.save_loaded_asset(mesh)


def make_wall_material(name, tex_id):
    folder = os.path.join(SOURCE, "ambientcg", tex_id)
    if not os.path.isdir(folder):
        log("missing " + folder)
        return
    tex_dest = DEST + "/Textures/" + tex_id
    imported = import_files([os.path.join(folder, f) for f in sorted(os.listdir(folder)) if f.endswith(".jpg")], tex_dest)
    tex = {p.split("_")[-1].split(".")[0]: assets.load_asset(p) for p in imported}
    path = DEST + "/Materials/" + name
    mat = assets.load_asset(path) if assets.does_asset_exist(path) else tools.create_asset(
        name, DEST + "/Materials", unreal.Material, unreal.MaterialFactoryNew())
    mel = unreal.MaterialEditingLibrary
    mel.delete_all_material_expressions(mat)
    for i, (key, prop, normal) in enumerate([
            ("Color", unreal.MaterialProperty.MP_BASE_COLOR, False),
            ("NormalDX", unreal.MaterialProperty.MP_NORMAL, True),
            ("Roughness", unreal.MaterialProperty.MP_ROUGHNESS, False),
            ("AmbientOcclusion", unreal.MaterialProperty.MP_AMBIENT_OCCLUSION, False)]):
        t = tex.get(key)
        if not t:
            continue
        if normal:
            t.set_editor_property("compression_settings", unreal.TextureCompressionSettings.TC_NORMALMAP)
        elif key != "Color":
            t.set_editor_property("srgb", False)
        node = mel.create_material_expression(mat, unreal.MaterialExpressionTextureSample, -400, i * 250)
        node.set_editor_property("texture", t)
        if normal:
            node.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_NORMAL)
        elif key != "Color":
            node.set_editor_property("sampler_type", unreal.MaterialSamplerType.SAMPLERTYPE_LINEAR_COLOR)
        mel.connect_material_property(node, "R" if key in ("Roughness", "AmbientOcclusion") else "RGB", prop)
    try:
        mel.recompile_material(mat)
    except RuntimeError as e:  # -nullrhi: no shader compile now; it compiles when first loaded with a renderer
        log("material %s saved uncompiled (%s)" % (name, str(e).split(":")[0]))
    assets.save_loaded_asset(mat)
    log("material " + path)


def main():
    lib = assets.load_asset(LIBRARY) if assets.does_asset_exist(LIBRARY) else tools.create_asset(
        "DA_OtukenModels", "/Game/Otuken", unreal.OtukenModelLibrary, unreal.DataAssetFactory())
    props = lib.get_editor_property("props")
    for key, (asset_id, collide) in PROPS.items():
        folder = os.path.join(SOURCE, "polyhaven", asset_id)
        gltf = [os.path.join(folder, f) for f in os.listdir(folder) if f.endswith((".gltf", ".glb"))] if os.path.isdir(folder) else []
        if not gltf:
            log("skip %s: no source in %s" % (key, folder))
            continue
        mesh = largest_mesh(import_files(gltf, DEST + "/" + key))
        if not mesh:
            log("skip %s: import gave no static mesh" % key)
            continue
        set_collision(mesh, collide)
        props[key] = mesh
        log("%s -> %s" % (key, mesh.get_path_name()))
    lib.set_editor_property("props", props)
    assets.save_loaded_asset(lib)
    for name, tex_id in TEXTURES.items():
        make_wall_material(name, tex_id)
    log("done: %d prop keys in %s" % (len(props), LIBRARY))


main()
