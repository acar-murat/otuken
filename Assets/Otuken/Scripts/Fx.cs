using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    /// <summary>Pooled ground rings, melee arcs, beams, pillars, domes, dirt bursts, and floating damage numbers.</summary>
    public sealed class Fx
    {
        sealed class Ring
        {
            public LineRenderer Lr;
            public Vector3 C;
            public float R0, R1, A0, A1, Life, Max, W;
            public Color Col;
            public bool Full;
        }

        sealed class Bit
        {
            public Transform T;
            public Renderer Rend;
            public Vector3 V;
            public float Life, Max, S, Grav;
        }

        sealed class TempProp
        {
            public GameObject Go;
            public float Life;
        }

        public struct FloatText
        {
            public Vector3 Pos;
            public string Text;
            public Color Col;
            public float Life;
            public bool Big;
        }

        readonly Transform root;
        readonly List<Ring> rings = new List<Ring>(), ringPool = new List<Ring>();
        readonly List<Bit> bits = new List<Bit>(), bitPool = new List<Bit>();
        readonly List<TempProp> props = new List<TempProp>();
        public readonly List<FloatText> Texts = new List<FloatText>();

        public Fx(Transform parent)
        {
            root = new GameObject("Fx").transform;
            if (parent != null) root.SetParent(parent, false);
        }

        Ring TakeRing()
        {
            Ring r;
            if (ringPool.Count > 0) { r = ringPool[ringPool.Count - 1]; ringPool.RemoveAt(ringPool.Count - 1); r.Lr.gameObject.SetActive(true); }
            else r = new Ring { Lr = Prim.Line(root, Color.white, 0.1f, false, true) };
            rings.Add(r);
            return r;
        }

        public void RingAt(Vector2 p, float r0, float r1, float life, Color col, float width = 0.10f)
        {
            var r = TakeRing();
            r.C = new Vector3(p.x, Steppe.Height(p.x, p.y) + 0.08f, p.y);
            r.R0 = r0; r.R1 = r1; r.Life = r.Max = life; r.Col = col; r.W = width; r.Full = true;
            r.Lr.loop = true;
            Shape(r, 0f);
        }

        public void Shockwave(Vector3 at, float radius, Color col, float life = 0.5f, float width = 0.14f)
        {
            RingAt(new Vector2(at.x, at.z), 0.3f, radius, life, col, width);
        }

        public void Swing(Vector2 p, float ang, float arc, float radius, float life, Color col)
        {
            var r = TakeRing();
            r.C = new Vector3(p.x, Steppe.Height(p.x, p.y) + 1.0f, p.y);
            r.R0 = radius * 0.72f; r.R1 = radius; r.A0 = ang - arc * 0.5f; r.A1 = ang + arc * 0.5f;
            r.Life = r.Max = life; r.Col = col; r.W = 0.14f; r.Full = false;
            r.Lr.loop = false;
            Shape(r, 0f);
        }

        void Shape(Ring r, float k)
        {
            float radius = Mathf.Lerp(r.R0, r.R1, k);
            float alpha = 1f - k;
            var c = new Color(r.Col.r, r.Col.g, r.Col.b, r.Col.a * alpha);
            r.Lr.startColor = r.Lr.endColor = c;
            r.Lr.widthMultiplier = r.W;
            if (r.Full) Prim.Circle(r.Lr, r.C, radius, 0f, 40);
            else Prim.Arc(r.Lr, r.C, radius, r.A0, r.A1, 14, 0f);
        }

        public void Burst(Vector2 p, Color col, int n, float speed)
        {
            Sparks(new Vector3(p.x, Steppe.Height(p.x, p.y) + 0.9f, p.y), col, n, speed, 0.08f, 12f);
        }

        public void Sparks(Vector3 at, Color col, int n, float speed, float size = 0.08f, float grav = 12f)
        {
            for (int i = 0; i < n; i++)
            {
                Bit b;
                if (bitPool.Count > 0) { b = bitPool[bitPool.Count - 1]; bitPool.RemoveAt(bitPool.Count - 1); b.T.gameObject.SetActive(true); }
                else
                {
                    var g = Prim.Make(PrimitiveType.Cube, root, Vector3.zero, Vector3.one, col, shadows: false);
                    b = new Bit { T = g.transform, Rend = g.GetComponent<Renderer>() };
                }
                b.Rend.sharedMaterial = Prim.Lit(col);
                b.T.position = at;
                var dir = Random.insideUnitSphere;
                dir.y = Mathf.Abs(dir.y) + 0.25f;
                b.V = dir.normalized * speed * Random.Range(0.4f, 1f);
                b.Life = b.Max = Random.Range(0.25f, 0.58f);
                b.S = size * Random.Range(0.7f, 1.3f);
                b.Grav = grav;
                b.T.localScale = Vector3.one * b.S;
                bits.Add(b);
            }
        }

        public void Dirt(Vector3 at, float scale = 1f)
        {
            Sparks(at + new Vector3(0f, 0.15f, 0f), new Color(0.42f, 0.31f, 0.20f), Mathf.RoundToInt(10 * Mathf.Clamp(scale, 0.5f, 2.5f)), 4.5f * Mathf.Sqrt(scale), 0.12f, 15f);
        }

        public void Smoke(Vector3 at, Color col, float radius, int count = 8, float life = 1.0f)
        {
            for (int i = 0; i < count; i++)
            {
                Bit b;
                if (bitPool.Count > 0) { b = bitPool[bitPool.Count - 1]; bitPool.RemoveAt(bitPool.Count - 1); b.T.gameObject.SetActive(true); }
                else
                {
                    var g = Prim.Make(PrimitiveType.Cube, root, Vector3.zero, Vector3.one, col, shadows: false);
                    b = new Bit { T = g.transform, Rend = g.GetComponent<Renderer>() };
                }
                b.Rend.sharedMaterial = Prim.Lit(col);
                b.T.position = at + Random.insideUnitSphere * (radius * 0.35f);
                b.V = new Vector3(Random.Range(-0.6f, 0.6f), Random.Range(0.8f, 2.0f), Random.Range(-0.6f, 0.6f));
                b.Life = b.Max = life * Random.Range(0.7f, 1.2f);
                b.S = radius * Random.Range(0.22f, 0.38f);
                b.Grav = -0.5f;
                b.T.localScale = Vector3.one * b.S;
                bits.Add(b);
            }
        }

        public void Pillar(Vector3 at, Color col, float height, float radius, float life)
        {
            var g = Prim.Make(PrimitiveType.Cylinder, root, at + new Vector3(0f, height * 0.5f, 0f), new Vector3(radius * 2f, height * 0.5f, radius * 2f), col, shadows: false);
            props.Add(new TempProp { Go = g, Life = life });
        }

        public GameObject Beam(Vector3 a, Vector3 b, Color col, float width, float life)
        {
            var go = new GameObject("Beam");
            go.transform.SetParent(root, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = Prim.LineMat;
            lr.startColor = lr.endColor = col;
            lr.widthMultiplier = width;
            lr.useWorldSpace = true;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            props.Add(new TempProp { Go = go, Life = life });
            return go;
        }

        public void PlaceBeam(GameObject beam, Vector3 a, Vector3 b)
        {
            if (beam == null) return;
            var lr = beam.GetComponent<LineRenderer>();
            if (lr != null) { lr.SetPosition(0, a); lr.SetPosition(1, b); }
        }

        public GameObject ZoneVisual(Vector2 at, float radius, Color col, float life, bool dome = false)
        {
            var go = new GameObject(dome ? "CopperPalace" : "Zone");
            go.transform.SetParent(root, false);
            float y = Steppe.Height(at.x, at.y);
            go.transform.position = new Vector3(at.x, y, at.y);
            var lr = Prim.Line(go.transform, col, 0.14f, true, false);
            Prim.Circle(lr, Vector3.zero, radius, 0.08f, 48);
            if (dome)
            {
                var lr2 = Prim.Line(go.transform, col, 0.08f, true, false);
                Prim.Circle(lr2, Vector3.zero, radius * 0.72f, 2.2f, 36);
                for (int i = 0; i < 6; i++)
                {
                    float a = Util.Tau * i / 6f;
                    Prim.Make(PrimitiveType.Cylinder, go.transform, new Vector3(Mathf.Cos(a) * radius, 1.3f, Mathf.Sin(a) * radius),
                        new Vector3(0.18f, 1.3f, 0.18f), col, shadows: false);
                }
            }
            props.Add(new TempProp { Go = go, Life = life + 0.1f });
            return go;
        }

        public void Text(Vector3 pos, string text, Color col, bool big = false)
        {
            if (Texts.Count > 45) Texts.RemoveAt(0);
            Texts.Add(new FloatText
            {
                Pos = pos + new Vector3(Random.Range(-0.18f, 0.18f), 0f, Random.Range(-0.18f, 0.18f)),
                Text = text, Col = col, Life = 0.85f, Big = big
            });
        }

        public void Tick(float dt)
        {
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                r.Life -= dt;
                if (r.Life <= 0f) { r.Lr.gameObject.SetActive(false); rings.RemoveAt(i); ringPool.Add(r); continue; }
                Shape(r, 1f - r.Life / r.Max);
            }
            for (int i = bits.Count - 1; i >= 0; i--)
            {
                var b = bits[i];
                b.Life -= dt;
                if (b.Life <= 0f) { b.T.gameObject.SetActive(false); bits.RemoveAt(i); bitPool.Add(b); continue; }
                b.V.y -= b.Grav * dt;
                b.T.position += b.V * dt;
                b.T.localScale = Vector3.one * (b.S * Mathf.Clamp01(b.Life / b.Max));
            }
            for (int i = props.Count - 1; i >= 0; i--)
            {
                var p = props[i];
                p.Life -= dt;
                if (p.Life <= 0f)
                {
                    if (p.Go != null) Object.Destroy(p.Go);
                    props.RemoveAt(i);
                }
            }
            for (int i = Texts.Count - 1; i >= 0; i--)
            {
                var t = Texts[i];
                t.Life -= dt;
                t.Pos.y += 0.8f * dt;
                if (t.Life <= 0f) Texts.RemoveAt(i); else Texts[i] = t;
            }
        }
    }
}
