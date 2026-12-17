using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;

namespace Otuken
{
    /// <summary>
    /// Runtime binary glTF 2.0 (.glb stored as TextAsset .bytes in Resources) loader and skeletal animator.
    /// Converts right-handed glTF (+X left, +Y up, +Z forward) to Unity left-handed (+X right, +Y up, +Z forward)
    /// via X-reflection S_x = diag(-1, 1, 1), preserving anatomical left/right and +Z forward facing.
    /// </summary>
    public static class GlbLoader
    {
        public sealed class ClipTrack
        {
            public int NodeIndex;
            public string Path; // "translation", "rotation", "scale"
            public bool Step;
            public float[] Times;
            public Vector4[] Values;
        }

        public sealed class ClipData
        {
            public string Name;
            public float Length;
            public readonly List<ClipTrack> Tracks = new List<ClipTrack>();
        }

        public sealed class PrimBuild
        {
            public Mesh Mesh;
            public Material Material;
            public bool Skinned;
        }

        public sealed class NodeDef
        {
            public string Name;
            public int Parent = -1;
            public int[] Children = Array.Empty<int>();
            public Vector3 Pos;
            public Quaternion Rot = Quaternion.identity;
            public Vector3 Scale = Vector3.one;
            public int MeshIndex = -1;
            public int SkinIndex = -1;
        }

        public sealed class SkinDef
        {
            public int[] Joints;
            public Matrix4x4[] BindPoses;
        }

        public sealed class Template
        {
            public NodeDef[] Nodes;
            public int[] RootNodes;
            public List<PrimBuild>[] Meshes;
            public SkinDef[] Skins;
            public readonly Dictionary<string, ClipData> Clips = new Dictionary<string, ClipData>();
        }

        static readonly Dictionary<string, Template> Cache = new Dictionary<string, Template>();

        public static void ClearCache() => Cache.Clear();

        public static GameObject Instantiate(string resourcePath, Transform parent, int maxShadowRenderers = 2)
        {
            var tpl = LoadTemplate(resourcePath);
            if (tpl == null) return null;

            var root = new GameObject(System.IO.Path.GetFileNameWithoutExtension(resourcePath));
            if (parent != null) root.transform.SetParent(parent, false);

            var transforms = new Transform[tpl.Nodes.Length];
            for (int i = 0; i < tpl.Nodes.Length; i++)
            {
                var nd = tpl.Nodes[i];
                var go = new GameObject(string.IsNullOrEmpty(nd.Name) ? "Node_" + i : nd.Name);
                var tr = go.transform;
                tr.localPosition = nd.Pos;
                tr.localRotation = nd.Rot;
                tr.localScale = nd.Scale;
                transforms[i] = tr;
            }

            for (int i = 0; i < tpl.Nodes.Length; i++)
            {
                int p = tpl.Nodes[i].Parent;
                transforms[i].SetParent(p >= 0 ? transforms[p] : root.transform, false);
                transforms[i].localPosition = tpl.Nodes[i].Pos;
                transforms[i].localRotation = tpl.Nodes[i].Rot;
                transforms[i].localScale = tpl.Nodes[i].Scale;
            }

            int shadowCount = 0;
            for (int i = 0; i < tpl.Nodes.Length; i++)
            {
                var nd = tpl.Nodes[i];
                if (nd.MeshIndex < 0 || nd.MeshIndex >= tpl.Meshes.Length) continue;
                var prims = tpl.Meshes[nd.MeshIndex];
                if (prims == null || prims.Count == 0) continue;

                SkinDef skin = (nd.SkinIndex >= 0 && nd.SkinIndex < tpl.Skins.Length) ? tpl.Skins[nd.SkinIndex] : null;
                Transform[] bones = null;
                if (skin != null)
                {
                    bones = new Transform[skin.Joints.Length];
                    for (int b = 0; b < skin.Joints.Length; b++) bones[b] = transforms[skin.Joints[b]];
                }

                for (int p = 0; p < prims.Count; p++)
                {
                    var pr = prims[p];
                    GameObject target = prims.Count == 1 ? transforms[i].gameObject : new GameObject(nd.Name + "_p" + p);
                    if (target != transforms[i].gameObject) target.transform.SetParent(transforms[i], false);

                    Renderer rend;
                    if (skin != null && pr.Skinned)
                    {
                        var smr = target.AddComponent<SkinnedMeshRenderer>();
                        pr.Mesh.bindposes = skin.BindPoses;
                        smr.sharedMesh = pr.Mesh;
                        smr.bones = bones;
                        smr.rootBone = bones.Length > 0 ? bones[0] : transforms[i];
                        smr.updateWhenOffscreen = false;
                        smr.localBounds = new Bounds(new Vector3(0f, 1f, 0f), new Vector3(2.5f, 3.0f, 2.5f));
                        rend = smr;
                    }
                    else
                    {
                        var mf = target.AddComponent<MeshFilter>();
                        mf.sharedMesh = pr.Mesh;
                        rend = target.AddComponent<MeshRenderer>();
                    }
                    rend.sharedMaterial = pr.Material;
                    bool cast = shadowCount < maxShadowRenderers;
                    rend.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    if (cast) shadowCount++;
                }
            }

            if (tpl.Clips.Count > 0)
            {
                var anim = root.AddComponent<GlbAnimator>();
                var restPos = new Vector3[tpl.Nodes.Length];
                var restRot = new Quaternion[tpl.Nodes.Length];
                var restScale = new Vector3[tpl.Nodes.Length];
                var upperMask = new bool[tpl.Nodes.Length];
                for (int i = 0; i < tpl.Nodes.Length; i++)
                {
                    restPos[i] = tpl.Nodes[i].Pos;
                    restRot[i] = tpl.Nodes[i].Rot;
                    restScale[i] = tpl.Nodes[i].Scale;
                    upperMask[i] = IsUpperBodyBone(tpl.Nodes[i].Name);
                }
                anim.Init(transforms, restPos, restRot, restScale, upperMask, tpl.Clips);
            }

            return root;
        }

        static readonly string[] UpperPrefixes =
        {
            "spine_02", "spine_03", "neck_01", "head", "clavicle", "upperarm", "lowerarm", "hand",
            "thumb", "index", "middle", "ring", "pinky"
        };

        static bool IsUpperBodyBone(string name)
        {
            if (string.IsNullOrEmpty(name)) return false;
            for (int i = 0; i < UpperPrefixes.Length; i++)
                if (name.StartsWith(UpperPrefixes[i], StringComparison.OrdinalIgnoreCase))
                    return true;
            return false;
        }

        public static Template LoadTemplate(string resourcePath)
        {
            if (Cache.TryGetValue(resourcePath, out var cached)) return cached;
            var asset = Resources.Load<TextAsset>(resourcePath);
            if (asset == null) return null;
            try
            {
                var tpl = ParseGlb(asset.bytes, resourcePath);
                Cache[resourcePath] = tpl;
                return tpl;
            }
            catch (Exception ex)
            {
                Debug.LogWarning("[OTUKEN] Failed to parse GLB " + resourcePath + ": " + ex.Message);
                Cache[resourcePath] = null;
                return null;
            }
        }

        static Template ParseGlb(byte[] bytes, string debugName)
        {
            if (bytes == null || bytes.Length < 20) return null;
            uint magic = BitConverter.ToUInt32(bytes, 0);
            if (magic != 0x46546C67u) return null; // "glTF"

            int pos = 12;
            string jsonText = null;
            byte[] binChunk = null;
            while (pos + 8 <= bytes.Length)
            {
                int chunkLen = (int)BitConverter.ToUInt32(bytes, pos);
                uint chunkType = BitConverter.ToUInt32(bytes, pos + 4);
                pos += 8;
                if (pos + chunkLen > bytes.Length) break;
                if (chunkType == 0x4E4F534Au) // JSON
                    jsonText = Encoding.UTF8.GetString(bytes, pos, chunkLen);
                else if (chunkType == 0x004E4942u) // BIN
                {
                    binChunk = new byte[chunkLen];
                    Buffer.BlockCopy(bytes, pos, binChunk, 0, chunkLen);
                }
                pos += chunkLen;
            }
            if (jsonText == null || binChunk == null) return null;

            var root = MiniJson.Parse(jsonText) as Dictionary<string, object>;
            if (root == null) return null;

            var bufferViews = GetList(root, "bufferViews");
            var accessors = GetList(root, "accessors");
            var images = GetList(root, "images");
            var textures = GetList(root, "textures");
            var materials = GetList(root, "materials");
            var meshes = GetList(root, "meshes");
            var nodes = GetList(root, "nodes");
            var skins = GetList(root, "skins");
            var animations = GetList(root, "animations");
            var scenes = GetList(root, "scenes");

            // Decode embedded textures
            var tex2d = new Texture2D[images.Count];
            for (int i = 0; i < images.Count; i++)
            {
                var im = images[i] as Dictionary<string, object>;
                if (im == null || !im.ContainsKey("bufferView")) continue;
                int bvIdx = GetInt(im, "bufferView");
                var bv = bufferViews[bvIdx] as Dictionary<string, object>;
                int offset = GetInt(bv, "byteOffset", 0);
                int length = GetInt(bv, "byteLength", 0);
                var raw = new byte[length];
                Buffer.BlockCopy(binChunk, offset, raw, 0, length);
                var t = new Texture2D(2, 2, TextureFormat.RGBA32, true);
                if (ImageConversion.LoadImage(t, raw, false))
                {
                    t.name = debugName + "_tex" + i;
                    tex2d[i] = t;
                }
            }

            // Build materials
            var builtMats = new Material[Mathf.Max(1, materials.Count)];
            for (int i = 0; i < materials.Count; i++)
            {
                var md = materials[i] as Dictionary<string, object>;
                builtMats[i] = BuildMaterial(md, textures, tex2d);
            }
            if (materials.Count == 0) builtMats[0] = Prim.Lit(new Color(0.75f, 0.72f, 0.68f));

            var tpl = new Template();

            // Nodes
            tpl.Nodes = new NodeDef[nodes.Count];
            for (int i = 0; i < nodes.Count; i++)
            {
                var nd = nodes[i] as Dictionary<string, object>;
                var def = new NodeDef
                {
                    Name = GetStr(nd, "name", "node_" + i),
                    MeshIndex = GetInt(nd, "mesh", -1),
                    SkinIndex = GetInt(nd, "skin", -1),
                };
                if (nd.TryGetValue("translation", out var tv) && tv is List<object> tl && tl.Count >= 3)
                    def.Pos = ConvertPos(ToF(tl[0]), ToF(tl[1]), ToF(tl[2]));
                if (nd.TryGetValue("rotation", out var rv) && rv is List<object> rl && rl.Count >= 4)
                    def.Rot = ConvertRot(ToF(rl[0]), ToF(rl[1]), ToF(rl[2]), ToF(rl[3]));
                if (nd.TryGetValue("scale", out var sv) && sv is List<object> sl && sl.Count >= 3)
                    def.Scale = new Vector3(ToF(sl[0]), ToF(sl[1]), ToF(sl[2]));
                if (nd.TryGetValue("children", out var cv) && cv is List<object> cl)
                {
                    def.Children = new int[cl.Count];
                    for (int c = 0; c < cl.Count; c++) def.Children[c] = Convert.ToInt32(cl[c]);
                }
                tpl.Nodes[i] = def;
            }
            for (int i = 0; i < tpl.Nodes.Length; i++)
                foreach (int c in tpl.Nodes[i].Children)
                    if (c >= 0 && c < tpl.Nodes.Length) tpl.Nodes[c].Parent = i;

            if (scenes.Count > 0 && scenes[0] is Dictionary<string, object> sc && sc.TryGetValue("nodes", out var sn) && sn is List<object> snl)
            {
                tpl.RootNodes = new int[snl.Count];
                for (int i = 0; i < snl.Count; i++) tpl.RootNodes[i] = Convert.ToInt32(snl[i]);
            }
            else
            {
                var roots = new List<int>();
                for (int i = 0; i < tpl.Nodes.Length; i++) if (tpl.Nodes[i].Parent < 0) roots.Add(i);
                tpl.RootNodes = roots.ToArray();
            }

            // Skins
            tpl.Skins = new SkinDef[skins.Count];
            for (int i = 0; i < skins.Count; i++)
            {
                var sd = skins[i] as Dictionary<string, object>;
                var jl = GetList(sd, "joints");
                var sk = new SkinDef { Joints = new int[jl.Count], BindPoses = new Matrix4x4[jl.Count] };
                for (int j = 0; j < jl.Count; j++) sk.Joints[j] = Convert.ToInt32(jl[j]);
                int ibmAcc = GetInt(sd, "inverseBindMatrices", -1);
                if (ibmAcc >= 0)
                    sk.BindPoses = ReadMatrices(accessors, bufferViews, binChunk, ibmAcc);
                else
                    for (int j = 0; j < jl.Count; j++) sk.BindPoses[j] = Matrix4x4.identity;
                tpl.Skins[i] = sk;
            }

            // Meshes
            tpl.Meshes = new List<PrimBuild>[meshes.Count];
            for (int m = 0; m < meshes.Count; m++)
            {
                var md = meshes[m] as Dictionary<string, object>;
                var prims = GetList(md, "primitives");
                var list = new List<PrimBuild>(prims.Count);
                for (int p = 0; p < prims.Count; p++)
                {
                    var pd = prims[p] as Dictionary<string, object>;
                    var attrs = pd["attributes"] as Dictionary<string, object>;
                    if (attrs == null || !attrs.ContainsKey("POSITION")) continue;

                    Vector3[] verts = ReadVec3(accessors, bufferViews, binChunk, GetInt(attrs, "POSITION"), true);
                    Vector3[] norms = attrs.ContainsKey("NORMAL") ? ReadVec3(accessors, bufferViews, binChunk, GetInt(attrs, "NORMAL"), true) : null;
                    Vector2[] uvs = attrs.ContainsKey("TEXCOORD_0") ? ReadUv(accessors, bufferViews, binChunk, GetInt(attrs, "TEXCOORD_0")) : null;
                    int[] tris = pd.ContainsKey("indices") ? ReadIndices(accessors, bufferViews, binChunk, GetInt(pd, "indices")) : DefaultIndices(verts.Length);

                    // Reverse triangle winding due to X-reflection
                    for (int t = 0; t + 2 < tris.Length; t += 3)
                    {
                        int tmp = tris[t + 1];
                        tris[t + 1] = tris[t + 2];
                        tris[t + 2] = tmp;
                    }

                    var mesh = new Mesh { name = GetStr(md, "name", "mesh_" + m) + "_" + p };
                    if (verts.Length > 65535) mesh.indexFormat = IndexFormat.UInt32;
                    mesh.vertices = verts;
                    if (norms != null && norms.Length == verts.Length) mesh.normals = norms;
                    if (uvs != null && uvs.Length == verts.Length) mesh.uv = uvs;

                    bool skinned = false;
                    if (attrs.ContainsKey("JOINTS_0") && attrs.ContainsKey("WEIGHTS_0"))
                    {
                        var bw = ReadBoneWeights(accessors, bufferViews, binChunk, GetInt(attrs, "JOINTS_0"), GetInt(attrs, "WEIGHTS_0"));
                        if (bw != null && bw.Length == verts.Length)
                        {
                            mesh.boneWeights = bw;
                            skinned = true;
                        }
                    }

                    mesh.triangles = tris;
                    if (norms == null || norms.Length != verts.Length) mesh.RecalculateNormals();
                    mesh.RecalculateBounds();

                    int matIdx = GetInt(pd, "material", 0);
                    Material mat = (matIdx >= 0 && matIdx < builtMats.Length) ? builtMats[matIdx] : builtMats[0];
                    list.Add(new PrimBuild { Mesh = mesh, Material = mat, Skinned = skinned });
                }
                tpl.Meshes[m] = list;
            }

            // Animations
            for (int a = 0; a < animations.Count; a++)
            {
                var ad = animations[a] as Dictionary<string, object>;
                string name = GetStr(ad, "name", "anim_" + a);
                var clip = new ClipData { Name = name };
                var samplers = GetList(ad, "samplers");
                var channels = GetList(ad, "channels");
                for (int c = 0; c < channels.Count; c++)
                {
                    var cd = channels[c] as Dictionary<string, object>;
                    if (!cd.TryGetValue("target", out var tv) || !(tv is Dictionary<string, object> target)) continue;
                    int nodeIdx = GetInt(target, "node", -1);
                    string path = GetStr(target, "path", "");
                    if (nodeIdx < 0 || (path != "translation" && path != "rotation" && path != "scale")) continue;

                    int sIdx = GetInt(cd, "sampler", -1);
                    if (sIdx < 0 || sIdx >= samplers.Count) continue;
                    var sd = samplers[sIdx] as Dictionary<string, object>;
                    string interp = GetStr(sd, "interpolation", "LINEAR");
                    if (interp == "CUBICSPLINE") continue;

                    float[] times = ReadScalars(accessors, bufferViews, binChunk, GetInt(sd, "input"));
                    Vector4[] vals;
                    if (path == "rotation")
                    {
                        var raw = ReadVec4(accessors, bufferViews, binChunk, GetInt(sd, "output"));
                        vals = new Vector4[raw.Length];
                        for (int k = 0; k < raw.Length; k++)
                        {
                            Quaternion q = ConvertRot(raw[k].x, raw[k].y, raw[k].z, raw[k].w);
                            vals[k] = new Vector4(q.x, q.y, q.z, q.w);
                        }
                    }
                    else
                    {
                        bool flipX = path == "translation";
                        var raw = ReadVec3(accessors, bufferViews, binChunk, GetInt(sd, "output"), flipX);
                        vals = new Vector4[raw.Length];
                        for (int k = 0; k < raw.Length; k++) vals[k] = new Vector4(raw[k].x, raw[k].y, raw[k].z, 0f);
                    }
                    if (times.Length == 0 || vals.Length < times.Length) continue;
                    if (times[times.Length - 1] > clip.Length) clip.Length = times[times.Length - 1];
                    clip.Tracks.Add(new ClipTrack { NodeIndex = nodeIdx, Path = path, Step = interp == "STEP", Times = times, Values = vals });
                }
                tpl.Clips[name] = clip;
            }

            return tpl;
        }

        static Vector3 ConvertPos(float x, float y, float z) => new Vector3(-x, y, z);
        static Quaternion ConvertRot(float x, float y, float z, float w) => new Quaternion(x, -y, -z, w).normalized;

        static Material BuildMaterial(Dictionary<string, object> md, List<object> textures, Texture2D[] tex2d)
        {
            Color baseCol = Color.white;
            Texture2D mainTex = null;
            float metallic = 0f, roughness = 0.85f;
            string alphaMode = md != null ? GetStr(md, "alphaMode", "OPAQUE") : "OPAQUE";
            bool doubleSided = md != null && md.TryGetValue("doubleSided", out var dsv) && dsv is bool dsb && dsb;

            if (md != null && md.TryGetValue("pbrMetallicRoughness", out var pv) && pv is Dictionary<string, object> pbr)
            {
                if (pbr.TryGetValue("baseColorFactor", out var bcf) && bcf is List<object> cl && cl.Count >= 4)
                {
                    // glTF baseColorFactor is linear; convert to sRGB color for Unity Material.color
                    baseCol = new Color(LinearToSrgb(ToF(cl[0])), LinearToSrgb(ToF(cl[1])), LinearToSrgb(ToF(cl[2])), ToF(cl[3]));
                }
                metallic = GetFloat(pbr, "metallicFactor", 0f);
                roughness = GetFloat(pbr, "roughnessFactor", 0.85f);
                if (pbr.TryGetValue("baseColorTexture", out var bct) && bct is Dictionary<string, object> ti)
                {
                    int tIdx = GetInt(ti, "index", -1);
                    if (tIdx >= 0 && tIdx < textures.Count && textures[tIdx] is Dictionary<string, object> td)
                    {
                        int srcIdx = GetInt(td, "source", -1);
                        if (srcIdx >= 0 && srcIdx < tex2d.Length) mainTex = tex2d[srcIdx];
                    }
                }
            }

            var mat = new Material(Prim.Lit(baseCol));
            mat.color = baseCol;
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", baseCol);
            if (mainTex != null)
            {
                mat.mainTexture = mainTex;
                if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", mainTex);
            }
            float smooth = Mathf.Clamp01(1f - roughness);
            if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smooth * 0.45f);
            if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smooth * 0.45f);
            if (mat.HasProperty("_Metallic")) mat.SetFloat("_Metallic", metallic);
            if (doubleSided && mat.HasProperty("_Cull")) mat.SetInt("_Cull", (int)CullMode.Off);

            if (alphaMode == "MASK" || alphaMode == "BLEND")
            {
                // Use alpha cutoff / cutout for eyelashes, eyebrows and hair cards so depth sorting stays clean
                if (mat.HasProperty("_Cutoff")) mat.SetFloat("_Cutoff", 0.35f);
                if (mat.HasProperty("_AlphaClip")) mat.SetFloat("_AlphaClip", 1f);
                if (mat.HasProperty("_Mode")) mat.SetFloat("_Mode", 1f); // Standard Cutout
                mat.EnableKeyword("_ALPHATEST_ON");
                mat.renderQueue = (int)RenderQueue.AlphaTest;
            }
            return mat;
        }

        static float LinearToSrgb(float c)
        {
            c = Mathf.Clamp01(c);
            return c <= 0.0031308f ? c * 12.92f : 1.055f * Mathf.Pow(c, 1f / 2.4f) - 0.055f;
        }

        static void GetAccInfo(List<object> accessors, List<object> views, int accIdx, out int offset, out int count, out int compType, out int stride, int elemBytes)
        {
            var acc = accessors[accIdx] as Dictionary<string, object>;
            int bvIdx = GetInt(acc, "bufferView", 0);
            var bv = views[bvIdx] as Dictionary<string, object>;
            offset = GetInt(bv, "byteOffset", 0) + GetInt(acc, "byteOffset", 0);
            count = GetInt(acc, "count", 0);
            compType = GetInt(acc, "componentType", 5126);
            stride = GetInt(bv, "byteStride", elemBytes);
            if (stride <= 0) stride = elemBytes;
        }

        static float[] ReadScalars(List<object> accessors, List<object> views, byte[] bin, int accIdx)
        {
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out int ct, out int stride, 4);
            var arr = new float[n];
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                arr[i] = ct == 5126 ? BitConverter.ToSingle(bin, p) : ct == 5123 ? BitConverter.ToUInt16(bin, p) : bin[p];
            }
            return arr;
        }

        static int[] ReadIndices(List<object> accessors, List<object> views, byte[] bin, int accIdx)
        {
            var acc = accessors[accIdx] as Dictionary<string, object>;
            int ct = GetInt(acc, "componentType", 5123);
            int eb = ct == 5125 ? 4 : ct == 5123 ? 2 : 1;
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out _, out int stride, eb);
            var arr = new int[n];
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                arr[i] = ct == 5125 ? (int)BitConverter.ToUInt32(bin, p) : ct == 5123 ? BitConverter.ToUInt16(bin, p) : bin[p];
            }
            return arr;
        }

        static int[] DefaultIndices(int count)
        {
            var arr = new int[count];
            for (int i = 0; i < count; i++) arr[i] = i;
            return arr;
        }

        static Vector3[] ReadVec3(List<object> accessors, List<object> views, byte[] bin, int accIdx, bool flipX)
        {
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out _, out int stride, 12);
            var arr = new Vector3[n];
            float sx = flipX ? -1f : 1f;
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                arr[i] = new Vector3(BitConverter.ToSingle(bin, p) * sx, BitConverter.ToSingle(bin, p + 4), BitConverter.ToSingle(bin, p + 8));
            }
            return arr;
        }

        static Vector2[] ReadUv(List<object> accessors, List<object> views, byte[] bin, int accIdx)
        {
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out _, out int stride, 8);
            var arr = new Vector2[n];
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                arr[i] = new Vector2(BitConverter.ToSingle(bin, p), 1f - BitConverter.ToSingle(bin, p + 4));
            }
            return arr;
        }

        static Vector4[] ReadVec4(List<object> accessors, List<object> views, byte[] bin, int accIdx)
        {
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out _, out int stride, 16);
            var arr = new Vector4[n];
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                arr[i] = new Vector4(BitConverter.ToSingle(bin, p), BitConverter.ToSingle(bin, p + 4), BitConverter.ToSingle(bin, p + 8), BitConverter.ToSingle(bin, p + 12));
            }
            return arr;
        }

        static Matrix4x4[] ReadMatrices(List<object> accessors, List<object> views, byte[] bin, int accIdx)
        {
            GetAccInfo(accessors, views, accIdx, out int off, out int n, out _, out int stride, 64);
            var arr = new Matrix4x4[n];
            for (int i = 0; i < n; i++)
            {
                int p = off + i * stride;
                var m = new Matrix4x4();
                for (int c = 0; c < 4; c++)
                    for (int r = 0; r < 4; r++)
                    {
                        float v = BitConverter.ToSingle(bin, p + (c * 4 + r) * 4);
                        if ((r == 0) ^ (c == 0)) v = -v; // S_x * M * S_x
                        m[r, c] = v;
                    }
                arr[i] = m;
            }
            return arr;
        }

        static BoneWeight[] ReadBoneWeights(List<object> accessors, List<object> views, byte[] bin, int jAccIdx, int wAccIdx)
        {
            var jAcc = accessors[jAccIdx] as Dictionary<string, object>;
            int jCt = GetInt(jAcc, "componentType", 5121);
            int jEb = jCt == 5123 ? 8 : 4;
            GetAccInfo(accessors, views, jAccIdx, out int jOff, out int n, out _, out int jStride, jEb);

            var wAcc = accessors[wAccIdx] as Dictionary<string, object>;
            int wCt = GetInt(wAcc, "componentType", 5126);
            int wEb = wCt == 5126 ? 16 : wCt == 5123 ? 8 : 4;
            GetAccInfo(accessors, views, wAccIdx, out int wOff, out int wn, out _, out int wStride, wEb);
            if (wn != n) return null;

            var arr = new BoneWeight[n];
            for (int i = 0; i < n; i++)
            {
                int jp = jOff + i * jStride;
                int j0, j1, j2, j3;
                if (jCt == 5123)
                {
                    j0 = BitConverter.ToUInt16(bin, jp);
                    j1 = BitConverter.ToUInt16(bin, jp + 2);
                    j2 = BitConverter.ToUInt16(bin, jp + 4);
                    j3 = BitConverter.ToUInt16(bin, jp + 6);
                }
                else
                {
                    j0 = bin[jp]; j1 = bin[jp + 1]; j2 = bin[jp + 2]; j3 = bin[jp + 3];
                }

                int wp = wOff + i * wStride;
                float w0, w1, w2, w3;
                if (wCt == 5126)
                {
                    w0 = BitConverter.ToSingle(bin, wp);
                    w1 = BitConverter.ToSingle(bin, wp + 4);
                    w2 = BitConverter.ToSingle(bin, wp + 8);
                    w3 = BitConverter.ToSingle(bin, wp + 12);
                }
                else if (wCt == 5123)
                {
                    w0 = BitConverter.ToUInt16(bin, wp) / 65535f;
                    w1 = BitConverter.ToUInt16(bin, wp + 2) / 65535f;
                    w2 = BitConverter.ToUInt16(bin, wp + 4) / 65535f;
                    w3 = BitConverter.ToUInt16(bin, wp + 6) / 65535f;
                }
                else
                {
                    w0 = bin[wp] / 255f; w1 = bin[wp + 1] / 255f; w2 = bin[wp + 2] / 255f; w3 = bin[wp + 3] / 255f;
                }

                float sum = w0 + w1 + w2 + w3;
                if (sum > 0.0001f) { float inv = 1f / sum; w0 *= inv; w1 *= inv; w2 *= inv; w3 *= inv; }
                else { w0 = 1f; w1 = w2 = w3 = 0f; }

                arr[i] = new BoneWeight
                {
                    boneIndex0 = j0, weight0 = w0,
                    boneIndex1 = j1, weight1 = w1,
                    boneIndex2 = j2, weight2 = w2,
                    boneIndex3 = j3, weight3 = w3
                };
            }
            return arr;
        }

        static List<object> GetList(Dictionary<string, object> d, string k)
            => d != null && d.TryGetValue(k, out var v) && v is List<object> l ? l : new List<object>();

        static string GetStr(Dictionary<string, object> d, string k, string def = "")
            => d != null && d.TryGetValue(k, out var v) && v != null ? v.ToString() : def;

        static int GetInt(Dictionary<string, object> d, string k, int def = 0)
            => d != null && d.TryGetValue(k, out var v) && v != null ? Convert.ToInt32(v, CultureInfo.InvariantCulture) : def;

        static float GetFloat(Dictionary<string, object> d, string k, float def = 0f)
            => d != null && d.TryGetValue(k, out var v) && v != null ? Convert.ToSingle(v, CultureInfo.InvariantCulture) : def;

        static float ToF(object v) => Convert.ToSingle(v, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Blends idle and pace-scaled run animations, with upper-body attack one-shot overlay and distance LOD.
    /// </summary>
    public sealed class GlbAnimator : MonoBehaviour
    {
        Transform[] nodes;
        Vector3[] restPos, restScale, tmpPos, tmpScale, atkPos, atkScale;
        Quaternion[] restRot, tmpRot, atkRot;
        bool[] upperMask;
        GlbLoader.ClipData idleClip, runClip, attackClip;

        public float RunLength { get; private set; } = 0.75f;
        public float MoveBlend;
        public float PaceScale = 1f;

        float idleTime, runTime, attackTime = -1f;
        float accumDt;

        public void Init(Transform[] trs, Vector3[] rPos, Quaternion[] rRot, Vector3[] rScale, bool[] upper, Dictionary<string, GlbLoader.ClipData> clips)
        {
            nodes = trs;
            restPos = rPos; restRot = rRot; restScale = rScale;
            upperMask = upper;
            int n = trs.Length;
            tmpPos = new Vector3[n]; tmpRot = new Quaternion[n]; tmpScale = new Vector3[n];
            atkPos = new Vector3[n]; atkRot = new Quaternion[n]; atkScale = new Vector3[n];

            clips.TryGetValue("idle", out idleClip);
            clips.TryGetValue("run", out runClip);
            clips.TryGetValue("attack", out attackClip);
            if (runClip != null && runClip.Length > 0.05f) RunLength = runClip.Length;
        }

        public void PlayAttack()
        {
            if (attackClip != null) attackTime = 0f;
        }

        public void Step(float dt, float lodInterval = 0f)
        {
            if (nodes == null) return;
            accumDt += dt;
            if (accumDt < lodInterval) return;
            float step = accumDt;
            accumDt = 0f;

            if (idleClip != null && idleClip.Length > 0f)
                idleTime = Mathf.Repeat(idleTime + step, idleClip.Length);
            if (runClip != null && runClip.Length > 0f)
                runTime = Mathf.Repeat(runTime + step * PaceScale, runClip.Length);

            float atkWeight = 0f;
            if (attackTime >= 0f && attackClip != null)
            {
                attackTime += step;
                if (attackTime >= attackClip.Length)
                    attackTime = -1f;
                else
                {
                    float fadeIn = Mathf.Clamp01(attackTime / 0.05f);
                    float fadeOut = Mathf.Clamp01((attackClip.Length - attackTime) / 0.15f);
                    atkWeight = Mathf.Min(fadeIn, fadeOut);
                }
            }

            int n = nodes.Length;
            Array.Copy(restPos, tmpPos, n);
            Array.Copy(restRot, tmpRot, n);
            Array.Copy(restScale, tmpScale, n);

            if (idleClip != null && MoveBlend < 0.999f)
                SampleClip(idleClip, idleTime, tmpPos, tmpRot, tmpScale, 1f);

            if (runClip != null && MoveBlend > 0.001f)
            {
                if (MoveBlend >= 0.999f)
                    SampleClip(runClip, runTime, tmpPos, tmpRot, tmpScale, 1f);
                else
                {
                    Array.Copy(restPos, atkPos, n);
                    Array.Copy(restRot, atkRot, n);
                    Array.Copy(restScale, atkScale, n);
                    SampleClip(runClip, runTime, atkPos, atkRot, atkScale, 1f);
                    for (int i = 0; i < n; i++)
                    {
                        tmpPos[i] = Vector3.Lerp(tmpPos[i], atkPos[i], MoveBlend);
                        tmpRot[i] = Quaternion.Slerp(tmpRot[i], atkRot[i], MoveBlend);
                        tmpScale[i] = Vector3.Lerp(tmpScale[i], atkScale[i], MoveBlend);
                    }
                }
            }

            if (atkWeight > 0.001f && attackClip != null)
            {
                Array.Copy(tmpPos, atkPos, n);
                Array.Copy(tmpRot, atkRot, n);
                Array.Copy(tmpScale, atkScale, n);
                SampleClip(attackClip, attackTime, atkPos, atkRot, atkScale, 1f);
                for (int i = 0; i < n; i++)
                {
                    if (!upperMask[i]) continue;
                    tmpPos[i] = Vector3.Lerp(tmpPos[i], atkPos[i], atkWeight);
                    tmpRot[i] = Quaternion.Slerp(tmpRot[i], atkRot[i], atkWeight);
                    tmpScale[i] = Vector3.Lerp(tmpScale[i], atkScale[i], atkWeight);
                }
            }

            for (int i = 0; i < n; i++)
            {
                var tr = nodes[i];
                if (tr == null) continue;
                tr.localPosition = tmpPos[i];
                tr.localRotation = tmpRot[i];
                tr.localScale = tmpScale[i];
            }
        }

        static void SampleClip(GlbLoader.ClipData clip, float t, Vector3[] outPos, Quaternion[] outRot, Vector3[] outScale, float weight)
        {
            var tracks = clip.Tracks;
            for (int i = 0; i < tracks.Count; i++)
            {
                var tr = tracks[i];
                int idx = tr.NodeIndex;
                if (idx < 0 || idx >= outPos.Length) continue;
                Vector4 v = EvalTrack(tr, t);
                if (tr.Path == "translation")
                    outPos[idx] = weight >= 1f ? new Vector3(v.x, v.y, v.z) : Vector3.Lerp(outPos[idx], new Vector3(v.x, v.y, v.z), weight);
                else if (tr.Path == "rotation")
                {
                    var q = new Quaternion(v.x, v.y, v.z, v.w);
                    outRot[idx] = weight >= 1f ? q : Quaternion.Slerp(outRot[idx], q, weight);
                }
                else if (tr.Path == "scale")
                    outScale[idx] = weight >= 1f ? new Vector3(v.x, v.y, v.z) : Vector3.Lerp(outScale[idx], new Vector3(v.x, v.y, v.z), weight);
            }
        }

        static Vector4 EvalTrack(GlbLoader.ClipTrack tr, float t)
        {
            var times = tr.Times;
            var vals = tr.Values;
            int n = times.Length;
            if (n == 1 || t <= times[0]) return vals[0];
            if (t >= times[n - 1]) return vals[n - 1];

            int lo = 0, hi = n - 1;
            while (hi - lo > 1)
            {
                int mid = (lo + hi) >> 1;
                if (times[mid] <= t) lo = mid; else hi = mid;
            }
            if (tr.Step) return vals[lo];
            float dt = times[hi] - times[lo];
            float k = dt > 1e-6f ? (t - times[lo]) / dt : 0f;
            if (tr.Path == "rotation")
            {
                var a = new Quaternion(vals[lo].x, vals[lo].y, vals[lo].z, vals[lo].w);
                var b = new Quaternion(vals[hi].x, vals[hi].y, vals[hi].z, vals[hi].w);
                var q = Quaternion.Slerp(a, b, k);
                return new Vector4(q.x, q.y, q.z, q.w);
            }
            return Vector4.Lerp(vals[lo], vals[hi], k);
        }
    }

    /// <summary>Compact recursive-descent JSON parser/serializer for GLB headers, Supabase REST payloads, and local configs.</summary>
    public static class MiniJson
    {
        public static object Parse(string json)
        {
            if (string.IsNullOrEmpty(json)) return null;
            int i = 0;
            return ParseValue(json, ref i);
        }

        static void SkipWs(string s, ref int i)
        {
            while (i < s.Length && char.IsWhiteSpace(s[i])) i++;
        }

        static object ParseValue(string s, ref int i)
        {
            SkipWs(s, ref i);
            if (i >= s.Length) return null;
            char c = s[i];
            if (c == '{') return ParseObj(s, ref i);
            if (c == '[') return ParseArr(s, ref i);
            if (c == '"') return ParseStr(s, ref i);
            if (c == 't' || c == 'f')
            {
                bool val = c == 't';
                i += val ? 4 : 5;
                return val;
            }
            if (c == 'n') { i += 4; return null; }
            return ParseNum(s, ref i);
        }

        static Dictionary<string, object> ParseObj(string s, ref int i)
        {
            var d = new Dictionary<string, object>();
            i++; // '{'
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == '}') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                string key = ParseStr(s, ref i);
                SkipWs(s, ref i);
                if (i < s.Length && s[i] == ':') i++;
                d[key] = ParseValue(s, ref i);
            }
            return d;
        }

        static List<object> ParseArr(string s, ref int i)
        {
            var l = new List<object>();
            i++; // '['
            while (true)
            {
                SkipWs(s, ref i);
                if (i >= s.Length) break;
                if (s[i] == ']') { i++; break; }
                if (s[i] == ',') { i++; continue; }
                l.Add(ParseValue(s, ref i));
            }
            return l;
        }

        static string ParseStr(string s, ref int i)
        {
            var sb = new StringBuilder();
            i++; // '"'
            while (i < s.Length)
            {
                char c = s[i++];
                if (c == '"') break;
                if (c == '\\' && i < s.Length)
                {
                    char e = s[i++];
                    switch (e)
                    {
                        case '"': sb.Append('"'); break;
                        case '\\': sb.Append('\\'); break;
                        case '/': sb.Append('/'); break;
                        case 'b': sb.Append('\b'); break;
                        case 'f': sb.Append('\f'); break;
                        case 'n': sb.Append('\n'); break;
                        case 'r': sb.Append('\r'); break;
                        case 't': sb.Append('\t'); break;
                        case 'u':
                            if (i + 4 <= s.Length && ushort.TryParse(s.Substring(i, 4), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort hex))
                            {
                                sb.Append((char)hex);
                                i += 4;
                            }
                            break;
                        default: sb.Append(e); break;
                    }
                }
                else sb.Append(c);
            }
            return sb.ToString();
        }

        static object ParseNum(string s, ref int i)
        {
            int start = i;
            bool isFloat = false;
            while (i < s.Length)
            {
                char c = s[i];
                if ((c >= '0' && c <= '9') || c == '-' || c == '+') { i++; continue; }
                if (c == '.' || c == 'e' || c == 'E') { isFloat = true; i++; continue; }
                break;
            }
            string sub = s.Substring(start, i - start);
            if (!isFloat && long.TryParse(sub, NumberStyles.Integer, CultureInfo.InvariantCulture, out long lv))
                return lv;
            if (double.TryParse(sub, NumberStyles.Float, CultureInfo.InvariantCulture, out double dv))
                return dv;
            return 0.0;
        }

        public static string Stringify(object obj)
        {
            var sb = new StringBuilder();
            WriteVal(sb, obj);
            return sb.ToString();
        }

        static void WriteVal(StringBuilder sb, object v)
        {
            if (v == null) { sb.Append("null"); return; }
            if (v is string str) { WriteStr(sb, str); return; }
            if (v is bool b) { sb.Append(b ? "true" : "false"); return; }
            if (v is IDictionary dict)
            {
                sb.Append('{');
                bool first = true;
                foreach (DictionaryEntry e in dict)
                {
                    if (!first) sb.Append(',');
                    first = false;
                    WriteStr(sb, e.Key.ToString());
                    sb.Append(':');
                    WriteVal(sb, e.Value);
                }
                sb.Append('}');
                return;
            }
            if (v is IList list)
            {
                sb.Append('[');
                for (int i = 0; i < list.Count; i++)
                {
                    if (i > 0) sb.Append(',');
                    WriteVal(sb, list[i]);
                }
                sb.Append(']');
                return;
            }
            if (v is float fv) { sb.Append(fv.ToString("R", CultureInfo.InvariantCulture)); return; }
            if (v is double dv) { sb.Append(dv.ToString("R", CultureInfo.InvariantCulture)); return; }
            sb.Append(Convert.ToString(v, CultureInfo.InvariantCulture));
        }

        static void WriteStr(StringBuilder sb, string s)
        {
            sb.Append('"');
            foreach (char c in s)
            {
                switch (c)
                {
                    case '"': sb.Append("\\\""); break;
                    case '\\': sb.Append("\\\\"); break;
                    case '\n': sb.Append("\\n"); break;
                    case '\r': sb.Append("\\r"); break;
                    case '\t': sb.Append("\\t"); break;
                    default:
                        if (c < ' ') sb.AppendFormat("\\u{0:x4}", (int)c);
                        else sb.Append(c);
                        break;
                }
            }
            sb.Append('"');
        }
    }
}
