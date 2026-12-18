using UnityEngine;

namespace Otuken.World
{
    /// <summary>
    /// Builds cover, scenery and landmarks from primitives at the SPEC 6.4 collider sizes. Authored meshes with
    /// LODs (SPEC 16.3.2) replace the visuals later; the colliders and the analytic geometry stay as they are.
    /// </summary>
    public sealed class PropBuilder
    {
        static readonly Color Stone = new Color(0.56f, 0.54f, 0.50f), DryStone = new Color(0.62f, 0.53f, 0.41f),
            Wood = new Color(0.44f, 0.30f, 0.18f), Felt = new Color(0.86f, 0.80f, 0.68f), Burnt = new Color(0.22f, 0.19f, 0.17f),
            Adobe = new Color(0.72f, 0.58f, 0.42f), Larch = new Color(0.20f, 0.33f, 0.16f), Gold = new Color(0.91f, 0.71f, 0.29f),
            Birch = new Color(0.90f, 0.88f, 0.82f), Leaf = new Color(0.42f, 0.55f, 0.22f), Bush = new Color(0.33f, 0.42f, 0.17f),
            YurtBand = new Color(0.62f, 0.2f, 0.14f);

        readonly Transform _root;
        readonly MaterialCache _mats;
        readonly WorldGeometry _geo;
        readonly HeightField _ground;

        public PropBuilder(Transform root, MaterialCache mats, WorldGeometry geo)
        {
            _root = root; _mats = mats; _geo = geo; _ground = geo.Ground;
        }

        // ---- primitives ----

        public GameObject Part(PrimitiveType type, Transform parent, Vector3 localPos, Vector3 scale, Color color,
            Vector3 euler = default, bool shadows = true, Material mat = null)
        {
            var go = GameObject.CreatePrimitive(type);
            Object.Destroy(go.GetComponent<Collider>());   // colliders are added on purpose, at spec sizes
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localEulerAngles = euler;
            go.transform.localScale = scale;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat != null ? mat : _mats.Get(color);
            if (!shadows) r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        public Transform Holder(string name, float x, float y, float z, float yawDeg = 0f)
        {
            var t = new GameObject(name).transform;
            t.SetParent(_root, false);
            t.localPosition = new Vector3(x, y, z);
            t.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
            return t;
        }

        // Unity yaw that turns local +x onto the wall direction (0 = +x, 90 = +z).
        static float WallYaw(float dirDeg) => -dirDeg;

        // ---- grid contents ----

        public void Wall(WallDef w)
        {
            float foot = w.IsStone ? _geo.WallFoot(w) : _ground.BaseHeight(w.X, w.Z);
            _geo.AddWall(w, foot);
            var t = Holder(w.Kind.ToString(), w.X, foot, w.Z, WallYaw(w.DirDeg));
            var box = t.gameObject.AddComponent<BoxCollider>();
            if (w.IsStone)
            {
                box.center = new Vector3(0f, (w.Height + 1f) * 0.5f - 1f, 0f);
                box.size = new Vector3(w.Length, w.Height + 1f, w.Thick);
            }
            else
            {
                box.center = new Vector3(0f, w.Height * 0.5f, 0f);
                box.size = new Vector3(w.Length, w.Height, w.Thick);
            }
            switch (w.Kind)
            {
                case WallKind.Tall:
                    Part(PrimitiveType.Cube, t, box.center, box.size, Stone);
                    Part(PrimitiveType.Cube, t, new Vector3(0f, w.Height + 0.04f, 0f), new Vector3(w.Length + 0.12f, 0.12f, w.Thick + 0.12f), Stone * 0.85f);
                    break;
                case WallKind.Low:
                    Part(PrimitiveType.Cube, t, box.center, box.size, DryStone);
                    break;
                case WallKind.Fence:
                    Part(PrimitiveType.Cube, t, new Vector3(0f, 0.55f, 0f), new Vector3(w.Length, 0.7f, 0.12f), Wood * 1.3f);
                    for (float u = -w.Length * 0.5f; u <= w.Length * 0.5f + 0.01f; u += 1f)
                        Part(PrimitiveType.Cube, t, new Vector3(u, 0.5f, 0f), new Vector3(0.1f, 1.0f, 0.1f), Wood, shadows: false);
                    break;
                case WallKind.Cart:
                case WallKind.Wagon:
                    bool wagon = w.Kind == WallKind.Wagon;
                    Part(PrimitiveType.Cube, t, new Vector3(0f, w.Height * 0.42f, 0f), new Vector3(w.Length * 0.85f, w.Height * 0.55f, w.Thick * 0.78f), Wood, new Vector3(wagon ? 18f : 8f, 0f, wagon ? 12f : -8f));
                    for (int s = -1; s <= 1; s += 2)
                        Part(PrimitiveType.Cylinder, t, new Vector3(w.Length * 0.25f * s, 0.6f, w.Thick * 0.5f * s), new Vector3(1.2f, 0.06f, 1.2f), Wood * 0.8f, new Vector3(90f, 0f, 0f));
                    break;
                case WallKind.Hut:
                    Part(PrimitiveType.Cube, t, box.center, box.size, Adobe);
                    Part(PrimitiveType.Cube, t, new Vector3(-w.Length * 0.2f, w.Height + 0.3f, 0f), new Vector3(w.Length * 0.5f, 0.6f, w.Thick), Adobe * 0.9f);
                    break;
                default:   // crates, bales, sacks
                    Part(PrimitiveType.Cube, t, new Vector3(-0.35f, 0.45f, 0f), new Vector3(0.9f, 0.9f, 1.2f), Wood * 1.2f);
                    Part(PrimitiveType.Cube, t, new Vector3(0.45f, 0.5f, 0f), new Vector3(0.75f, 1.0f, 1.0f), new Color(0.78f, 0.68f, 0.40f));
                    break;
            }
        }

        public void Obstacle(ObstacleDef o, int seed)
        {
            float y = _ground.BaseHeight(o.X, o.Z);
            _geo.AddObstacle(o, y);
            o.Collider(out float h, out float cy);
            var t = Holder(o.Kind.ToString(), o.X, y, o.Z, (seed * 47) % 360);
            var cap = t.gameObject.AddComponent<CapsuleCollider>();
            cap.radius = o.Radius; cap.height = Mathf.Max(h, o.Radius * 2f); cap.center = new Vector3(0f, cy, 0f);
            float r = o.Radius;
            switch (o.Kind)
            {
                case ObstacleKind.Rock:
                    Part(PrimitiveType.Sphere, t, new Vector3(0f, 0.7f, 0f), new Vector3(r * 2.1f, 1.9f, r * 1.8f), Stone * 0.9f, new Vector3(8f, 0f, 12f));
                    break;
                case ObstacleKind.Balbal:
                    Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.9f, 0f), new Vector3(r * 1.3f, 0.9f, r), Stone);
                    Part(PrimitiveType.Sphere, t, new Vector3(0f, 2.0f, 0f), new Vector3(r * 1.1f, r * 1.2f, r), Stone * 1.05f);
                    break;
                case ObstacleKind.Larch:
                {
                    var needles = seed % 5 == 0 ? Gold * 0.85f : Larch;
                    Part(PrimitiveType.Cylinder, t, new Vector3(0f, 3.6f, 0f), new Vector3(0.3f, 3.6f, 0.3f), Wood);
                    for (int i = 0; i < 4; i++)
                    {
                        float s = 2.4f - i * 0.5f;
                        Part(PrimitiveType.Sphere, t, new Vector3(0f, 2.6f + i * 1.15f, 0f), new Vector3(s, 1.4f, s), needles);
                    }
                    break;
                }
                case ObstacleKind.Birch:
                    Part(PrimitiveType.Cylinder, t, new Vector3(0f, 2.7f, 0f), new Vector3(0.26f, 2.7f, 0.26f), Birch);
                    Part(PrimitiveType.Sphere, t, new Vector3(0f, 4.6f, 0f), new Vector3(2.6f, 2.8f, 2.6f), Leaf);
                    break;
                case ObstacleKind.RuinedYurt:
                {
                    var felt = seed % 3 == 0 ? Burnt : Felt * 0.8f;
                    Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.55f, 0f), new Vector3(r * 2f, 0.55f, r * 2f), felt);
                    Part(PrimitiveType.Cube, t, new Vector3(0.4f, 1.3f, 0.2f), new Vector3(0.12f, 1.6f, 0.12f), Wood, new Vector3(0f, 0f, 25f));
                    break;
                }
                case ObstacleKind.Yurt:
                    Yurt(t, YurtBand);
                    break;
                case ObstacleKind.KutTree:
                    Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.5f, 0f), new Vector3(0.4f, 1.5f, 0.4f), Birch);
                    Part(PrimitiveType.Sphere, t, new Vector3(0f, 3.9f, 0f), new Vector3(3.4f, 2.6f, 3.4f), Color.Lerp(Leaf, Gold, 0.35f));
                    for (int i = 0; i < 14; i++)   // ring of ovoo stones at r 0.95
                    {
                        float a = i * Mathf.PI * 2f / 14f;
                        Part(PrimitiveType.Sphere, t, new Vector3(Mathf.Cos(a) * 0.95f, 0.1f, Mathf.Sin(a) * 0.95f), Vector3.one * 0.28f, Stone, shadows: false);
                    }
                    break;
            }
        }

        /// <summary>A whole yurt: felt drum, dome, band in the given colour (team colour for camp yurts).</summary>
        public void Yurt(Transform t, Color band)
        {
            Part(PrimitiveType.Cylinder, t, new Vector3(0f, 0.75f, 0f), new Vector3(4.4f, 0.75f, 4.4f), Felt);
            Part(PrimitiveType.Cylinder, t, new Vector3(0f, 1.2f, 0f), new Vector3(4.46f, 0.12f, 4.46f), band);
            Part(PrimitiveType.Sphere, t, new Vector3(0f, 1.5f, 0f), new Vector3(4.4f, 2.5f, 4.4f), Felt * 0.95f);
            Part(PrimitiveType.Cylinder, t, new Vector3(0f, 3.4f, 0f), new Vector3(0.06f, 1.9f, 0.06f), Wood, shadows: false);
        }

        public void BushAt(P2 p, int seed)
        {
            _geo.AddBush(p);
            var t = Holder("Bush", p.X, _ground.BaseHeight(p.X, p.Z), p.Z, seed * 61 % 360);
            Part(PrimitiveType.Sphere, t, new Vector3(0.25f, 0.45f, 0f), new Vector3(1.6f, 1.0f, 1.4f), Bush);
            Part(PrimitiveType.Sphere, t, new Vector3(-0.4f, 0.4f, 0.3f), new Vector3(1.2f, 0.85f, 1.2f), Bush * 1.1f);
        }

        public void Animal(HerdDef a, int seed)
        {
            var coat = a.Cow ? new Color(0.35f, 0.24f, 0.16f) : (seed % 2 == 0 ? new Color(0.45f, 0.30f, 0.18f) : new Color(0.70f, 0.66f, 0.58f));
            var t = Holder(a.Cow ? "Cow" : "Horse", a.X, _ground.BaseHeight(a.X, a.Z), a.Z, seed * 83 % 360);
            Part(PrimitiveType.Cube, t, new Vector3(0f, 1.1f, 0f), new Vector3(0.6f, 0.65f, 1.6f), coat);
            Part(PrimitiveType.Cube, t, new Vector3(0f, 0.9f, 0.95f), new Vector3(0.3f, 0.35f, 0.6f), coat, new Vector3(40f, 0f, 0f));
            for (int i = 0; i < 4; i++)
                Part(PrimitiveType.Cube, t, new Vector3(i % 2 == 0 ? -0.2f : 0.2f, 0.4f, i < 2 ? 0.6f : -0.6f), new Vector3(0.14f, 0.8f, 0.14f), coat * 0.8f, shadows: false);
        }

        // ---- shared field and landmarks ----

        public void FlatDisc(string name, float x, float z, float radius, Color c, float lift = 0.03f)
        {
            var t = Holder(name, x, _ground.BaseHeight(x, z), z);
            Part(PrimitiveType.Cylinder, t, new Vector3(0f, lift, 0f), new Vector3(radius * 2f, 0.02f, radius * 2f), c, shadows: false);
        }

        public Light Omni(Transform parent, Vector3 localPos, Color c, float range, float intensity)
        {
            var go = new GameObject("Light");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        public void SolidBox(string name, float x, float z, float yawDeg, Vector3 size, float centreY, Color c, Material mat = null)
        {
            float y = _ground.BaseHeight(x, z);
            _geo.AddBox(x, z, y + centreY - size.y * 0.5f, size.x, size.y, size.z, -yawDeg);
            var t = Holder(name, x, y, z, yawDeg);
            var box = t.gameObject.AddComponent<BoxCollider>();
            box.center = new Vector3(0f, centreY, 0f); box.size = size;
            Part(PrimitiveType.Cube, t, box.center, size, c, mat: mat);
        }

        /// <summary>A flat strip of quads following a polyline, 0.1 m above the ground (escort route, SPEC 7.4.11).</summary>
        public void Ribbon(string name, P2[] path, float width, Color c)
        {
            float len = HeightField.PathLength(path);
            int n = Mathf.Max(2, Mathf.CeilToInt(len / 0.4f) + 1);
            var v = new Vector3[n * 2]; var tri = new int[(n - 1) * 6]; var uv = new Vector2[n * 2];
            for (int i = 0; i < n; i++)
            {
                float d = len * i / (n - 1);
                var p = HeightField.PathPoint(path, d, out var dir);
                var side = new Vector3(-dir.Z, 0f, dir.X) * (width * 0.5f);
                var ctr = new Vector3(p.X, 0f, p.Z);
                v[2 * i] = ctr - side; v[2 * i + 1] = ctr + side;
                for (int k = 0; k < 2; k++) v[2 * i + k].y = _ground.Height(v[2 * i + k].x, v[2 * i + k].z) + 0.1f;
                uv[2 * i] = new Vector2(0f, d); uv[2 * i + 1] = new Vector2(1f, d);
                if (i < n - 1)
                {
                    int b = i * 6, q = 2 * i;
                    tri[b] = q; tri[b + 1] = q + 2; tri[b + 2] = q + 1; tri[b + 3] = q + 1; tri[b + 4] = q + 2; tri[b + 5] = q + 3;
                }
            }
            var mesh = new Mesh { name = name, vertices = v, uv = uv, triangles = tri };
            mesh.RecalculateNormals();
            var go = new GameObject(name);
            go.transform.SetParent(_root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = _mats.Get(c);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        public void Arch(string name, P2 at, P2 dir, Color banner)
        {
            var t = Holder(name, at.X, _ground.BaseHeight(at.X, at.Z), at.Z, Mathf.Atan2(dir.X, dir.Z) * Mathf.Rad2Deg);
            for (int s = -1; s <= 1; s += 2)
                Part(PrimitiveType.Cylinder, t, new Vector3(1.9f * s, 1.6f, 0f), new Vector3(0.3f, 1.6f, 0.3f), Wood);
            Part(PrimitiveType.Cube, t, new Vector3(0f, 3.45f, 0f), new Vector3(4.4f, 0.25f, 0.3f), Wood);
            Part(PrimitiveType.Cube, t, new Vector3(0f, 2.8f, 0f), new Vector3(1.4f, 1.0f, 0.05f), banner, shadows: false);
        }
    }
}
