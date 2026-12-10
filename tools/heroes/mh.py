"""MPFB (MakeHuman for Blender) helpers: build a CC0 human, swap its materials for plain glTF-friendly PBR ones.

Run inside Blender 5.x with the MPFB extension and the makehuman_system_assets (CC0) pack installed.
"""
import os
import bpy

from bl_ext.user_default.mpfb.services.humanservice import HumanService
from bl_ext.user_default.mpfb.services.assetservice import AssetService
from bl_ext.user_default.mpfb.services.objectservice import ObjectService


def clear_scene():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def build_human(spec: dict, proxy: str = ""):
    """spec: phenotype, skin, eyes, eyebrows, eyelashes, hair. Returns (basemesh, rig)."""
    info = HumanService._create_default_human_info_dict()
    info["name"] = spec["key"]
    ph = info["phenotype"]
    for k, v in spec.get("phenotype", {}).items():
        ph[k] = v
    info["rig"] = "game_engine"
    info["eyes"] = "low-poly.mhclo"
    info["eyebrows"] = spec.get("eyebrows", "eyebrow001") + ".mhclo"
    info["eyelashes"] = spec.get("eyelashes", "eyelashes01") + ".mhclo"
    info["hair"] = (spec["hair"] + ".mhclo") if spec.get("hair") else ""
    info["proxy"] = (proxy + ".proxy") if proxy else ""
    info["targets"] = [{"target": t, "value": v} for t, v in spec.get("targets", {}).items()]
    info["skin_mhmat"] = ""
    info["skin_material_type"] = "NONE"
    info["eyes_material_type"] = "NONE"
    st = HumanService.get_default_deserialization_settings()
    st["subdiv_levels"] = 0
    st["material_instances"] = "NEVER"
    st["override_skin_model"] = "NONE"
    basemesh = HumanService.deserialize_from_dict(info, st)
    rig = ObjectService.find_object_of_type_amongst_nearest_relatives(basemesh, "Skeleton")
    return basemesh, rig


def mhmat_texture(asset: str, subdir: str) -> str | None:
    """Absolute path of the diffuse texture named in an asset's .mhmat."""
    path = AssetService.find_asset_absolute_path(asset + ".mhmat", asset_subdir=subdir)
    if not path:
        return None
    with open(path, encoding="utf8") as f:
        for line in f:
            p = line.split()
            if len(p) >= 2 and p[0] == "diffuseTexture":
                return os.path.join(os.path.dirname(path), os.path.basename(p[1]))
    return None


def pbr(name: str, color=(0.8, 0.8, 0.8, 1.0), tex: str | None = None, rough=0.7, metal=0.0,
        alpha: str = "OPAQUE", tint=None):
    """A Principled material the glTF exporter understands (texture straight into Base Color)."""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    b = nt.nodes.get("Principled BSDF")
    b.inputs["Base Color"].default_value = color
    b.inputs["Roughness"].default_value = rough
    b.inputs["Metallic"].default_value = metal
    if tex and os.path.exists(tex):
        img = bpy.data.images.load(tex, check_existing=True)
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = img
        if tint is not None:
            mix = nt.nodes.new("ShaderNodeMix")
            mix.data_type = "RGBA"
            mix.blend_type = "MULTIPLY"
            mix.inputs["Factor"].default_value = 1.0
            nt.links.new(t.outputs["Color"], mix.inputs[6])
            mix.inputs[7].default_value = tint
            nt.links.new(mix.outputs[2], b.inputs["Base Color"])
        else:
            nt.links.new(t.outputs["Color"], b.inputs["Base Color"])
        if alpha != "OPAQUE":
            nt.links.new(t.outputs["Alpha"], b.inputs["Alpha"])
    if alpha == "CLIP":
        m.surface_render_method = "DITHERED"
    elif alpha == "BLEND":
        m.surface_render_method = "BLENDED"
    return m


def set_material(obj, mat):
    obj.data.materials.clear()
    obj.data.materials.append(mat)


def children_of_type(basemesh, kind: str):
    return ObjectService.find_object_of_type_amongst_nearest_relatives(basemesh, kind)
