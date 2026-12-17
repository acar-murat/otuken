using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>
    /// Swinging capes, cloaks, mantles, braids and wings. The hero GLBs skin these meshes straight to the
    /// spine, so there are no cloth bones for a spring-bone system to drive. At load this adds a short
    /// three-joint chain under the bone that holds each such mesh, re-weights the mesh onto it (top rows
    /// stay glued, the hem follows the chain), and then runs a verlet spring per joint after animation,
    /// the same method as the free UniVRM and UnityChan spring bones. Off on the Low preset.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public sealed class SpringCloth : MonoBehaviour
    {
        static readonly string[] Swingy = { "cape", "cloak", "mantle", "braid", "wings" };
        const int Joints = 3;

        /// <summary>Per source mesh: the re-weighted copy plus the chain layout (shared by every instance).</summary>
        sealed class Rig
        {
            public Mesh Mesh;
            public int Anchor;           // index into the renderer's bones
            public Vector3[] Points;     // chain joint positions + tip, in the anchor bone's space
            public bool Ok;
        }

        static readonly Dictionary<Mesh, Rig> rigs = new Dictionary<Mesh, Rig>();

        sealed class Chain
        {
            public Transform[] J = new Transform[Joints];
            public Vector3[] Axis = new Vector3[Joints];   // local offset from joint to next point
            public Vector3[] Cur = new Vector3[Joints], Prev = new Vector3[Joints];
            public float Stiff, Drag;
        }

        readonly List<Chain> chains = new List<Chain>();
        Vector3 lastRoot;

        public static void Attach(GameObject model)
        {
            if (model == null) return;
            SpringCloth sc = null;
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                string n = smr.name.ToLowerInvariant();
                if (n.Contains("collar")) continue;
                bool hit = false;
                foreach (var s in Swingy) if (n.Contains(s)) hit = true;
                if (!hit || smr.sharedMesh == null || smr.bones == null || smr.bones.Length == 0) continue;

                var rig = GetRig(smr);
                if (rig == null || !rig.Ok) continue;
                if (sc == null) sc = model.AddComponent<SpringCloth>();
                sc.Build(smr, rig, n.Contains("braid") ? 0.10f : 0.06f);
            }
            if (sc != null) sc.lastRoot = model.transform.position;
        }

        static Rig GetRig(SkinnedMeshRenderer smr)
        {
            var src = smr.sharedMesh;
            if (rigs.TryGetValue(src, out var cached)) return cached;
            var rig = new Rig();
            rigs[src] = rig;

            var verts = src.vertices;
            var bw = src.boneWeights;
            var bp = src.bindposes;
            if (verts.Length == 0 || bw.Length != verts.Length || bp.Length != smr.bones.Length) return rig;

            float top = float.MinValue, bottom = float.MaxValue;
            foreach (var v in verts) { top = Mathf.Max(top, v.y); bottom = Mathf.Min(bottom, v.y); }
            float len = top - bottom;
            if (len < 0.08f) return rig;

            // Anchor: the bone holding most of the top band.
            var score = new float[bp.Length];
            float band = top - len * 0.15f;
            for (int i = 0; i < verts.Length; i++)
            {
                if (verts[i].y < band) continue;
                var w = bw[i];
                score[w.boneIndex0] += w.weight0; score[w.boneIndex1] += w.weight1;
                score[w.boneIndex2] += w.weight2; score[w.boneIndex3] += w.weight3;
            }
            int anchor = 0;
            for (int b = 1; b < score.Length; b++) if (score[b] > score[anchor]) anchor = b;
            var toAnchor = bp[anchor];

            // Chain points: the centre of each horizontal slice of the mesh, in anchor space.
            var pts = new Vector3[Joints + 1];
            for (int k = 0; k <= Joints; k++)
            {
                float y = top - len * k / Joints;
                Vector3 sum = Vector3.zero; int cnt = 0;
                for (int i = 0; i < verts.Length; i++)
                    if (Mathf.Abs(verts[i].y - y) < len / (Joints * 2f)) { sum += toAnchor.MultiplyPoint3x4(verts[i]); cnt++; }
                pts[k] = cnt > 0 ? sum / cnt : (k > 0 ? pts[k - 1] + toAnchor.MultiplyVector(Vector3.down) * (len / Joints) : toAnchor.MultiplyPoint3x4(new Vector3(0f, y, 0f)));
            }

            // New bones go after the existing ones; bind pose = joint offset applied after the anchor's.
            int baseIdx = bp.Length;
            var newBp = new Matrix4x4[bp.Length + Joints];
            bp.CopyTo(newBp, 0);
            for (int k = 0; k < Joints; k++) newBp[baseIdx + k] = Matrix4x4.Translate(-pts[k]) * toAnchor;

            var newW = new BoneWeight[bw.Length];
            var tmp = new List<KeyValuePair<int, float>>(8);
            for (int i = 0; i < verts.Length; i++)
            {
                float t = Mathf.Clamp01((top - verts[i].y) / len);
                float s = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.08f, 0.6f, t)); // glue the top rows
                float u = t * Joints;
                int k0 = Mathf.Clamp(Mathf.FloorToInt(u), 0, Joints - 1);
                float f = Mathf.Clamp01(u - k0);
                tmp.Clear();
                var w = bw[i];
                Add(tmp, w.boneIndex0, w.weight0 * (1f - s)); Add(tmp, w.boneIndex1, w.weight1 * (1f - s));
                Add(tmp, w.boneIndex2, w.weight2 * (1f - s)); Add(tmp, w.boneIndex3, w.weight3 * (1f - s));
                if (k0 + 1 < Joints) { Add(tmp, baseIdx + k0, s * (1f - f)); Add(tmp, baseIdx + k0 + 1, s * f); }
                else Add(tmp, baseIdx + k0, s);
                tmp.Sort((a, b) => b.Value.CompareTo(a.Value));
                float total = 0f;
                for (int q = 0; q < Mathf.Min(4, tmp.Count); q++) total += tmp[q].Value;
                if (total <= 1e-5f) { newW[i] = w; continue; }
                var o = new BoneWeight();
                if (tmp.Count > 0) { o.boneIndex0 = tmp[0].Key; o.weight0 = tmp[0].Value / total; }
                if (tmp.Count > 1) { o.boneIndex1 = tmp[1].Key; o.weight1 = tmp[1].Value / total; }
                if (tmp.Count > 2) { o.boneIndex2 = tmp[2].Key; o.weight2 = tmp[2].Value / total; }
                if (tmp.Count > 3) { o.boneIndex3 = tmp[3].Key; o.weight3 = tmp[3].Value / total; }
                newW[i] = o;
            }

            var mesh = Object.Instantiate(src);
            mesh.name = src.name + "_spring";
            mesh.boneWeights = newW;
            mesh.bindposes = newBp;
            rig.Mesh = mesh;
            rig.Anchor = anchor;
            rig.Points = pts;
            rig.Ok = true;
            return rig;
        }

        static void Add(List<KeyValuePair<int, float>> list, int bone, float w)
        {
            if (w <= 0f) return;
            for (int i = 0; i < list.Count; i++)
                if (list[i].Key == bone) { list[i] = new KeyValuePair<int, float>(bone, list[i].Value + w); return; }
            list.Add(new KeyValuePair<int, float>(bone, w));
        }

        void Build(SkinnedMeshRenderer smr, Rig rig, float stiff)
        {
            var anchor = smr.bones[rig.Anchor];
            var c = new Chain { Stiff = stiff, Drag = 0.12f };
            Transform parent = anchor;
            Vector3 parentPt = Vector3.zero;
            for (int k = 0; k < Joints; k++)
            {
                var j = new GameObject(smr.name + "_spring" + k).transform;
                j.SetParent(parent, false);
                j.localPosition = rig.Points[k] - parentPt;
                j.localRotation = Quaternion.identity;
                j.localScale = Vector3.one;
                c.J[k] = j;
                c.Axis[k] = rig.Points[k + 1] - rig.Points[k];
                parent = j;
                parentPt = rig.Points[k];
            }
            for (int k = 0; k < Joints; k++) { c.Cur[k] = c.Prev[k] = c.J[k].TransformPoint(c.Axis[k]); }

            var bones = smr.bones;
            var nb = new Transform[bones.Length + Joints];
            bones.CopyTo(nb, 0);
            for (int k = 0; k < Joints; k++) nb[bones.Length + k] = c.J[k];
            smr.sharedMesh = rig.Mesh;
            smr.bones = nb;
            chains.Add(c);
        }

        void LateUpdate()
        {
            float dt = Mathf.Min(Time.deltaTime, 0.05f);
            bool off = Look.Level == 0;
            bool teleported = (transform.position - lastRoot).sqrMagnitude > 4f;
            lastRoot = transform.position;
            Vector3 gravity = Vector3.down * 0.6f * dt * dt * 60f;

            foreach (var c in chains)
            {
                float stiff = 1f - Mathf.Pow(1f - c.Stiff, dt * 60f);
                float keep = Mathf.Pow(1f - c.Drag, dt * 60f);
                for (int k = 0; k < Joints; k++)
                {
                    var j = c.J[k];
                    if (j == null) continue;
                    j.localRotation = Quaternion.identity;
                    Vector3 rest = j.TransformPoint(c.Axis[k]);
                    if (off || teleported || dt <= 0f) { c.Cur[k] = c.Prev[k] = rest; continue; }

                    Vector3 next = c.Cur[k] + (c.Cur[k] - c.Prev[k]) * keep + (rest - c.Cur[k]) * stiff + gravity;
                    Vector3 restDir = rest - j.position;
                    float segLen = restDir.magnitude;
                    if (segLen < 1e-4f) continue;
                    Vector3 dir = next - j.position;
                    // Limit the swing so the cloth never folds into the body.
                    float ang = Vector3.Angle(restDir, dir);
                    if (ang > 55f) dir = Vector3.Slerp(restDir, dir, 55f / ang);
                    next = j.position + dir.normalized * segLen;
                    c.Prev[k] = c.Cur[k];
                    c.Cur[k] = next;
                    j.rotation = Quaternion.FromToRotation(restDir, next - j.position) * j.rotation;
                }
            }
        }
    }
}
