"""Import the baked sounds and effect textures, and build the effect materials (docs/SPEC.md 14-15).

Runs inside the Unreal Editor (Python Editor Script Plugin), headless:
  UnrealEditor-Cmd.exe Otuken.uproject -run=pythonscript -script="tools/import_audio_fx.py" -unattended -nullrhi

Bake the sources first: python tools/bake_sounds.py and python tools/bake_fx.py.
Safe to run again: assets are reimported in place and the materials rebuilt.

Sounds go to /Game/Otuken/Audio/<name> (menu_music and wind loop). Effects (/Game/Otuken/Fx):
- M_FxAdd     unlit additive sprite; colour and alpha per instance (custom data 0-3); texture parameter "Tex";
              fades out within 0.8-3.2 m of the camera (SPEC 15.5.1). Instances MI_FxSoft and MI_FxRing.
- M_FxSmoke   unlit alpha-blended puff (SPEC 15.1 smoke), same per-instance colour and alpha.
- M_FxSolid   unlit opaque colour per instance: magic projectiles, bursts, dirt (SPEC 15.5.2).
- M_FxDome    unlit translucent fresnel shell (SPEC 15.1 dome).
- M_FxFlash   hit-flash overlay: vector "Color" x scalar "Amount", additive (SPEC 4.6 hit flash).
"""
import os

import unreal

PROJECT = unreal.Paths.convert_relative_path_to_full(unreal.Paths.project_dir())
SOUNDS = os.path.join(PROJECT, "SourceAssets", "Sounds")
FX = os.path.join(PROJECT, "SourceAssets", "Fx")
AUDIO_DEST = "/Game/Otuken/Audio"
FX_DEST = "/Game/Otuken/Fx"
LOOPING = ("menu_music", "wind")

assets = unreal.EditorAssetLibrary
tools = unreal.AssetToolsHelpers.get_asset_tools()
mel = unreal.MaterialEditingLibrary
MP = unreal.MaterialProperty


def log(msg):
    unreal.log("[import_audio_fx] " + msg)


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
    return [p for t in tasks for p in t.imported_object_paths]


def material(name):
    path = FX_DEST + "/" + name
    mat = assets.load_asset(path) if assets.does_asset_exist(path) else tools.create_asset(
        name, FX_DEST, unreal.Material, unreal.MaterialFactoryNew())
    mel.delete_all_material_expressions(mat)
    mat.set_editor_property("shading_model", unreal.MaterialShadingModel.MSM_UNLIT)
    mat.set_editor_property("used_with_instanced_static_meshes", True)
    return mat


def node(mat, cls, x, y, **props):
    n = mel.create_material_expression(mat, cls, x, y)
    for k, v in props.items():
        n.set_editor_property(k, v)
    return n


def mul(mat, a, b, x, y, a_out="", b_out=""):
    m = node(mat, unreal.MaterialExpressionMultiply, x, y)
    mel.connect_material_expressions(a, a_out, m, "A")
    mel.connect_material_expressions(b, b_out, m, "B")
    return m


def instance_colour(mat, x, y):
    """Per-instance RGB (custom data 0-2) and alpha (custom data 3)."""
    rgb = node(mat, unreal.MaterialExpressionPerInstanceCustomData3Vector, x, y, data_index=0)
    alpha = node(mat, unreal.MaterialExpressionPerInstanceCustomData, x, y + 150, data_index=3)
    return rgb, alpha


def near_fade(mat, x, y):
    """saturate((pixel depth - 80 cm) / 240 cm): 0 within 0.8 m of the camera, 1 from 3.2 m."""
    depth = node(mat, unreal.MaterialExpressionPixelDepth, x - 450, y)
    sub = node(mat, unreal.MaterialExpressionSubtract, x - 300, y, const_b=80.0)
    mel.connect_material_expressions(depth, "", sub, "A")
    div = node(mat, unreal.MaterialExpressionDivide, x - 150, y, const_b=240.0)
    mel.connect_material_expressions(sub, "", div, "A")
    sat = node(mat, unreal.MaterialExpressionSaturate, x, y)
    mel.connect_material_expressions(div, "", sat, "")
    return sat


def finish(mat):
    try:
        mel.recompile_material(mat)
    except RuntimeError as e:  # -nullrhi: compiles when first loaded with a renderer
        log("material %s saved uncompiled (%s)" % (mat.get_name(), str(e).split(":")[0]))
    assets.save_loaded_asset(mat)
    log("material " + mat.get_path_name())


def make_add(soft):
    mat = material("M_FxAdd")
    mat.set_editor_property("blend_mode", unreal.BlendMode.BLEND_ADDITIVE)
    mat.set_editor_property("two_sided", True)
    tex = node(mat, unreal.MaterialExpressionTextureSampleParameter2D, -900, 0, parameter_name="Tex", texture=soft)
    rgb, alpha = instance_colour(mat, -900, 250)
    shape = mul(mat, tex, alpha, -600, 100, "A", "")
    faded = mul(mat, shape, near_fade(mat, -900, 450), -400, 150)
    mel.connect_material_property(mul(mat, rgb, faded, -200, 100), "", MP.MP_EMISSIVE_COLOR)
    finish(mat)
    return mat


def make_smoke(smoke):
    mat = material("M_FxSmoke")
    mat.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    mat.set_editor_property("two_sided", True)
    tex = node(mat, unreal.MaterialExpressionTextureSample, -900, 0, texture=smoke)
    rgb, alpha = instance_colour(mat, -900, 250)
    mel.connect_material_property(rgb, "", MP.MP_EMISSIVE_COLOR)
    op = mul(mat, mul(mat, tex, alpha, -600, 100, "A", ""), near_fade(mat, -900, 450), -300, 150)
    mel.connect_material_property(op, "", MP.MP_OPACITY)
    finish(mat)


def make_solid():
    mat = material("M_FxSolid")
    mat.set_editor_property("blend_mode", unreal.BlendMode.BLEND_OPAQUE)
    rgb, _ = instance_colour(mat, -600, 0)
    mel.connect_material_property(rgb, "", MP.MP_EMISSIVE_COLOR)
    finish(mat)


def make_dome():
    mat = material("M_FxDome")
    mat.set_editor_property("blend_mode", unreal.BlendMode.BLEND_TRANSLUCENT)
    mat.set_editor_property("two_sided", True)
    rgb, alpha = instance_colour(mat, -900, 0)
    fres = node(mat, unreal.MaterialExpressionFresnel, -900, 300, exponent=3.0, base_reflect_fraction=0.12)
    rim = mul(mat, fres, alpha, -600, 250)
    mel.connect_material_property(mul(mat, rgb, node(mat, unreal.MaterialExpressionConstant, -600, 0, r=1.5), -300, 0), "", MP.MP_EMISSIVE_COLOR)
    op = mul(mat, rim, near_fade(mat, -900, 500), -300, 300)
    mel.connect_material_property(op, "", MP.MP_OPACITY)
    finish(mat)


def make_flash():
    mat = material("M_FxFlash")
    mat.set_editor_property("blend_mode", unreal.BlendMode.BLEND_ADDITIVE)
    col = node(mat, unreal.MaterialExpressionVectorParameter, -600, 0, parameter_name="Color", default_value=unreal.LinearColor(1, 1, 1, 1))
    amt = node(mat, unreal.MaterialExpressionScalarParameter, -600, 200, parameter_name="Amount", default_value=0.0)
    mel.connect_material_property(mul(mat, col, amt, -300, 100), "", MP.MP_EMISSIVE_COLOR)
    finish(mat)


def make_instance(name, parent, tex):
    path = FX_DEST + "/" + name
    mi = assets.load_asset(path) if assets.does_asset_exist(path) else tools.create_asset(
        name, FX_DEST, unreal.MaterialInstanceConstant, unreal.MaterialInstanceConstantFactoryNew())
    mel.set_material_instance_parent(mi, parent)
    mel.set_material_instance_texture_parameter_value(mi, "Tex", tex)
    assets.save_loaded_asset(mi)
    log("instance " + path)


def main():
    wavs = sorted(os.path.join(SOUNDS, f) for f in os.listdir(SOUNDS) if f.endswith(".wav"))
    for p in import_files(wavs, AUDIO_DEST):
        wave = assets.load_asset(p)
        if isinstance(wave, unreal.SoundWave):
            wave.set_editor_property("looping", wave.get_name() in LOOPING)
            assets.save_loaded_asset(wave)
    log("%d sounds in %s" % (len(wavs), AUDIO_DEST))

    pngs = sorted(os.path.join(FX, f) for f in os.listdir(FX) if f.endswith(".png"))
    tex = {}
    for p in import_files(pngs, FX_DEST):
        t = assets.load_asset(p)
        if isinstance(t, unreal.Texture2D):
            t.set_editor_property("lod_group", unreal.TextureGroup.TEXTUREGROUP_EFFECTS)
            t.set_editor_property("mip_gen_settings", unreal.TextureMipGenSettings.TMGS_FROM_TEXTURE_GROUP)
            assets.save_loaded_asset(t)
            tex[t.get_name()] = t
    add = make_add(tex["T_FxSoft"])
    make_instance("MI_FxSoft", add, tex["T_FxSoft"])
    make_instance("MI_FxRing", add, tex["T_FxRing"])
    make_smoke(tex["T_FxSmoke"])
    make_solid()
    make_dome()
    make_flash()
    log("done")


main()
