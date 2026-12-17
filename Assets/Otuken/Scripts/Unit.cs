using System.Collections.Generic;
using UnityEngine;

namespace Otuken
{
    public sealed class BotState
    {
        public float Think, StrafeT, OffT, Strafe = 1f, Seen, Jit, Chk, UnT, UnA, PathT;
        public Vector2 Off, Last, PathGoal;
        public Unit Tgt, Ward;
        public int PathI, PathNavVer;
        public readonly List<Vector2> Path = new List<Vector2>();
        public bool WantAlt, WantSkill, WantSkill2, WantUlt, AbilReady;
    }

    /// <summary>
    /// One hero on the field: state, CharacterController physics, Steppe ground clamping,
    /// rigged GLB hero model (with procedural stand-in fallback), pools, statuses, and gait lean.
    /// Ported from scripts/unit.gd.
    /// </summary>
    public sealed class Unit : MonoBehaviour
    {
        public const int LayerUnits = 1 << 8;
        public const float Gravity = 24.0f;
        public const float EyeHeight = 1.62f;
        public const float HeadHeight = 1.50f;
        public const float JumpSpeed = 7.5f;
        public const float ArmorCut = 0.30f;

        struct GaitDef { public float Pace, Lean; public string Steps; public bool Hover; }

        static GaitDef GetGait(string key)
        {
            var hs = HeroScripts.Get(key);
            if (hs != null) return new GaitDef { Pace = hs.GaitPace, Lean = hs.GaitLean, Steps = hs.GaitSteps, Hover = hs.GaitHover };
            switch (key)
            {
                case "alp": return new GaitDef { Pace = 2.6f, Lean = 0.45f, Steps = "armored" };
                case "asena": return new GaitDef { Pace = 2.2f, Lean = 0.75f, Steps = "light" };
                case "mergen": return new GaitDef { Pace = 2.5f, Lean = 0.50f, Steps = "light" };
                case "umay": return new GaitDef { Pace = 2.4f, Lean = 0.30f, Steps = "medium" };
                case "tepegoz": return new GaitDef { Pace = 3.3f, Lean = 0.20f, Steps = "heavy" };
                case "albasti": return new GaitDef { Pace = 2.2f, Lean = 0.60f, Steps = "", Hover = true };
                case "sulmus": return new GaitDef { Pace = 2.4f, Lean = 0.65f, Steps = "light" };
                case "erlik": return new GaitDef { Pace = 2.8f, Lean = 0.25f, Steps = "heavy" };
                default: return new GaitDef { Pace = 2.6f, Lean = 0.45f, Steps = "medium" };
            }
        }

        public Hero Hero;
        public Kit Kit;
        public int Team;
        public bool IsPlayer;
        public int Peer;
        public string PlayerName = "";

        public float Ang, Pitch;
        public float Hp, MaxHp, Armor, ArmorMax, Shield, ShieldMax, Over, SinceHurt = 9f;
        public float R = 0.5f;
        public bool Alive = true;
        public float Respawn, FireT, AltT, SkillT = 1.5f, Skill2T = 1.0f, SinceFire = 9f, Ult;

        public readonly Dictionary<string, float> St = new Dictionary<string, float>();
        public readonly Dictionary<string, object> Stv = new Dictionary<string, object>();
        public float DotT;
        public readonly float[] Guilty = new float[8];
        public bool SavedUsed;
        public Vector3 DeathPos;
        public float PlayerHitT = -99f, Hit0T = -1f;

        public bool Dashing, DashJump;
        public string DashKind = "";
        public float DashT, DashDmg, DashDrop;
        public Vector2 DashVel;
        public readonly HashSet<Unit> DashHit = new HashSet<Unit>();

        public float ShieldT, Stun, Invuln, Belly;
        public int Kills, Deaths, Assists;
        public float Dealt, Healed;
        public Vector2 Home, Vel2;
        public Vector3 Velocity;
        public float DmgMul = 1f, Jitter, React;
        public BotState Ai;
        public string StepDue = "";
        public int GhostCode;
        public string DisguiseKey = "";

        CharacterController cc;
        Transform holder, modelRoot, shieldArc;
        LineRenderer statusRing;
        GlbAnimator anim;
        Transform trueHolder;
        GlbAnimator trueAnim;

        bool firstPerson, ghost, onFloor;
        float yawVis, gaitPhase, stuckT, flashUntil;
        Vector2 prevVel, smoothAcc, lean;
        readonly List<Renderer> renderers = new List<Renderer>();
        readonly List<Material> origMats = new List<Material>();
        Material flashMat;

        public string DisplayName => !string.IsNullOrEmpty(PlayerName) ? PlayerName : (Hero != null ? Hero.Name : "Rider");
        public Vector2 Pos2 => new Vector2(transform.position.x, transform.position.z);
        public Vector3 Chest => transform.position + new Vector3(0f, 1.15f, 0f);
        public Vector3 Eye => transform.position + new Vector3(0f, EyeHeight, 0f);
        public Vector2 Dir2 => new Vector2(Mathf.Cos(Ang), Mathf.Sin(Ang));
        public bool IsOnFloor => onFloor;

        public Vector3 AimDir
        {
            get
            {
                float c = Mathf.Cos(Pitch);
                return new Vector3(Mathf.Cos(Ang) * c, Mathf.Sin(Pitch), Mathf.Sin(Ang) * c);
            }
        }

        public void Setup(Hero h, int team, bool player, Vector3 skill)
        {
            Hero = h;
            Kit = HeroDb.KitFor(h);
            Team = team;
            IsPlayer = player;
            R = Kit.Radius;

            Vector2 pools = HeroDb.PoolsFor(h.Key);
            ArmorMax = pools.x;
            ShieldMax = pools.y;
            MaxHp = Mathf.Max(1f, Kit.Hp - ArmorMax - ShieldMax);
            Refill();

            gameObject.name = h.Name + (player ? " (Player)" : "");
            gameObject.layer = 8; // Units layer
            if (!player)
            {
                DmgMul = skill.x; Jitter = skill.y; React = skill.z;
                Ai = new BotState { Strafe = Random.value < 0.5f ? 1f : -1f };
            }
            Ang = team == 0 ? 0f : Mathf.PI;

            if (cc == null) cc = gameObject.AddComponent<CharacterController>();
            cc.radius = R;
            cc.height = 2.0f;
            cc.center = new Vector3(0f, 1.0f, 0f);
            cc.slopeLimit = 50f;
            cc.stepOffset = 0.45f;
            cc.minMoveDistance = 0f;

            holder = BuildHeroVisual(h, team, R / HeroDb.M, transform, out anim);
            modelRoot = holder.GetChild(0);
            CacheRenderers();
            BuildRings();
        }

        public void ChangeHero(Hero h)
        {
            ClearDisguise();
            if (holder != null) Destroy(holder.gameObject);
            holder = null; modelRoot = null; anim = null; statusRing = null; shieldArc = null;
            renderers.Clear(); origMats.Clear();
            Ult = 0f;
            bool fp = firstPerson;
            Setup(h, Team, IsPlayer, new Vector3(DmgMul, Jitter, React));
            if (fp) SetFirstPerson(true);
        }

        void CacheRenderers()
        {
            renderers.Clear();
            origMats.Clear();
            if (holder == null) return;
            foreach (var r in holder.GetComponentsInChildren<Renderer>(true))
            {
                if (r is LineRenderer) continue;
                renderers.Add(r);
                origMats.Add(r.sharedMaterial);
            }
        }

        public void Flash(Color c)
        {
            if (holder == null || firstPerson || renderers.Count == 0) return;
            if (flashMat == null) flashMat = Prim.Lit(Color.white);
            flashMat.color = c;
            for (int i = 0; i < renderers.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterial = flashMat;
            flashUntil = Time.time + 0.08f;
        }

        void ClearFlashIfDone()
        {
            if (flashUntil <= 0f || Time.time < flashUntil) return;
            flashUntil = 0f;
            for (int i = 0; i < renderers.Count && i < origMats.Count; i++)
                if (renderers[i] != null) renderers[i].sharedMaterial = origMats[i];
        }

        public void SetFirstPerson(bool on)
        {
            firstPerson = on;
            if (holder != null) holder.gameObject.SetActive(!on && !(ghost && GhostCode == 2));
        }

        public bool HasStatus(string s) => St.TryGetValue(s, out float t) && t > 0f;

        public void Give(string s, float t, object val = null)
        {
            if (St.TryGetValue(s, out float cur)) St[s] = Mathf.Max(cur, t);
            else St[s] = t;
            if (val != null) Stv[s] = val;
        }

        public float ValFloat(string s, float fallback = 0f)
            => HasStatus(s) && Stv.TryGetValue(s, out var v) && v is float fv ? fv : fallback;

        public Unit ValUnit(string s)
            => HasStatus(s) && Stv.TryGetValue(s, out var v) ? v as Unit : null;

        public bool Untouchable => Invuln > 0f || HasStatus("hidden") || HasStatus("under") || HasStatus("swallowed");
        public bool CanAct => Stun <= 0f && !(HasStatus("hidden") || HasStatus("swallowed") || HasStatus("pinned") || HasStatus("riding"));

        public void SetGhost(bool on, bool sink = true)
        {
            ghost = on;
            GhostCode = on ? (sink ? 1 : 2) : 0;
            gameObject.layer = on ? 2 : 8; // Ignore Raycast while ghosted
            if (holder != null)
            {
                holder.localPosition = new Vector3(0f, (on && sink) ? -1.9f : 0f, 0f);
                holder.gameObject.SetActive(!firstPerson && !(on && !sink));
            }
        }

        public void SetDisguise(Hero h)
        {
            ClearDisguise();
            if (h == null) return;
            DisguiseKey = h.Key;
            trueHolder = holder;
            trueAnim = anim;
            if (trueHolder != null) trueHolder.gameObject.SetActive(false);
            holder = BuildHeroVisual(h, Team == 0 ? 1 : 0, R / HeroDb.M, transform, out anim);
            modelRoot = holder.GetChild(0);
            CacheRenderers();
            BuildRings();
            holder.gameObject.SetActive(!firstPerson);
        }

        public void ClearDisguise()
        {
            DisguiseKey = "";
            if (trueHolder == null) return;
            if (holder != null) Destroy(holder.gameObject);
            holder = trueHolder;
            anim = trueAnim;
            trueHolder = null;
            trueAnim = null;
            modelRoot = holder.GetChild(0);
            CacheRenderers();
            holder.gameObject.SetActive(!firstPerson);
        }

        public float TotalMax => MaxHp + ArmorMax + ShieldMax;
        public float Total => Hp + Armor + Shield + Over;
        public float HpFrac => Mathf.Clamp01((Hp + Armor + Shield) / Mathf.Max(1f, TotalMax));

        public void Refill()
        {
            Hp = MaxHp;
            Armor = ArmorMax;
            Shield = ShieldMax;
            Over = 0f;
        }

        public float Absorb(float amt)
        {
            SinceHurt = 0f;
            float t = Mathf.Min(Over, amt); Over -= t; amt -= t;
            t = Mathf.Min(Shield, amt); Shield -= t; amt -= t;
            if (Armor > 0f && amt > 0f)
            {
                float cut = amt * (1f - ArmorCut);
                t = Mathf.Min(Armor, cut);
                Armor -= t;
                amt = (cut - t) / (1f - ArmorCut);
            }
            return amt;
        }

        public void TickPools(float dt)
        {
            SinceHurt += dt;
            if (SinceHurt > 3.0f && Shield < ShieldMax)
                Shield = Mathf.Min(ShieldMax, Shield + 35f * dt);
            if (Over > 0f)
                Over = Mathf.Max(0f, Over - 3f * dt);
        }

        public void SetAlive(bool v)
        {
            Alive = v;
            if (cc != null) cc.enabled = v;
            if (holder != null) holder.gameObject.SetActive(v && !firstPerson);
            if (!v) { Velocity = Vector3.zero; Vel2 = Vector2.zero; }
        }

        public void Place(Vector2 p)
        {
            bool was = cc != null && cc.enabled;
            if (was) cc.enabled = false;
            transform.position = new Vector3(p.x, Steppe.Height(p.x, p.y) + 0.12f, p.y);
            if (was) cc.enabled = true;
            Velocity = Vector3.zero;
            Vel2 = Vector2.zero;
            onFloor = true;
        }

        public void MoveGround(Vector2 hVel, float dt, bool jump = false)
        {
            if (cc == null || !cc.enabled) return;
            Velocity.x = hVel.x;
            Velocity.z = hVel.y;
            if (onFloor)
                Velocity.y = jump ? JumpSpeed : -2.5f;
            else
                Velocity.y -= Gravity * dt;

            Vector3 before = transform.position;
            CollisionFlags flags = cc.Move(Velocity * dt);
            onFloor = (flags & CollisionFlags.Below) != 0;

            Vector3 realVel = dt > 1e-5f ? (transform.position - before) / dt : Vector3.zero;
            UnstickCrater(hVel, realVel, dt);

            Vector2 cur2 = Pos2;
            Vector2 clamped = Steppe.ClampToField(cur2, R);
            float groundY = Steppe.Height(clamped.x, clamped.y);
            // Fix #4c11fde: units more than 0.35 m below ground are snapped back onto the surface
            bool fixXZ = (clamped - cur2).sqrMagnitude > 0.0001f;
            bool fixY = transform.position.y < groundY - 0.35f;
            if (fixXZ || fixY)
            {
                cc.enabled = false;
                transform.position = new Vector3(clamped.x, fixY ? groundY + 0.08f : transform.position.y, clamped.y);
                cc.enabled = true;
                if (fixY) { Velocity.y = Mathf.Max(Velocity.y, 0f); onFloor = true; }
            }
            else if (transform.position.y <= groundY + 0.06f && Velocity.y <= 0f)
            {
                onFloor = true;
            }

            Vel2 = new Vector2(realVel.x, realVel.z);
        }

        void UnstickCrater(Vector2 hVel, Vector3 realVel, float dt)
        {
            float want = hVel.magnitude;
            float got = new Vector2(realVel.x, realVel.z).magnitude;
            bool low = transform.position.y < Steppe.BaseHeight(transform.position.x, transform.position.z) - 0.4f;
            if (want > 1.0f && got < want * 0.3f && low)
            {
                stuckT += dt;
                if (stuckT > 0.6f)
                {
                    stuckT = -0.6f;
                    Velocity = new Vector3(hVel.x, JumpSpeed * 1.2f, hVel.y);
                    cc.Move(Velocity * dt);
                    onFloor = false;
                }
            }
            else if (stuckT > 0f) stuckT = 0f;
            else stuckT = Mathf.Min(stuckT + dt, 0f);
        }

        public void PlayAttack()
        {
            if (anim != null) anim.PlayAttack();
        }

        public void SyncVisuals(float time, float dt, Camera cam)
        {
            ClearFlashIfDone();
            if (!Alive || holder == null) return;

            var g = GetGait(!string.IsNullOrEmpty(DisguiseKey) ? DisguiseKey : Hero.Key);
            float yaw = Util.Yaw(Ang);
            yawVis = IsPlayer ? yaw : Mathf.LerpAngle(yawVis, yaw, 1f - Mathf.Exp(-dt * 20f));
            holder.localRotation = Quaternion.Euler(0f, yawVis, 0f);

            bool moving = Vel2.magnitude > 0.3f;
            float pace = Mathf.Clamp(Vel2.magnitude / Mathf.Max(0.5f, g.Pace), 0.7f, 1.8f);
            if (anim != null)
            {
                anim.MoveBlend = Mathf.Lerp(anim.MoveBlend, moving ? 1f : 0f, 1f - Mathf.Exp(-dt * (moving ? 9f : 12f)));
                anim.PaceScale = moving ? pace : 1f;
                float lod = 0f;
                if (cam != null && !IsPlayer)
                {
                    float d2 = (cam.transform.position - transform.position).sqrMagnitude;
                    lod = d2 < 625f ? 0f : (d2 < 2500f ? 0.05f : 0.10f);
                }
                anim.Step(dt, lod);
            }
            else if (modelRoot != null)
            {
                modelRoot.localPosition = new Vector3(0f, moving ? Mathf.Abs(Mathf.Sin(time * 11f)) * 0.05f : 0f, 0f);
            }

            if (modelRoot != null)
            {
                if (dt > 0f)
                {
                    Vector2 a = Vector2.ClampMagnitude((Vel2 - prevVel) / dt, 30f);
                    prevVel = Vel2;
                    smoothAcc = Vector2.Lerp(smoothAcc, a, 1f - Mathf.Exp(-dt * 8f));
                    Vector2 fwd = Dir2;
                    Vector2 right = new Vector2(fwd.y, -fwd.x);
                    Vector2 want = new Vector2(Mathf.Atan(Vector2.Dot(smoothAcc, fwd) / 9.8f), -Mathf.Atan(Vector2.Dot(smoothAcc, right) / 9.8f)) * g.Lean;
                    want.x = Mathf.Clamp(want.x, -0.22f, 0.22f);
                    want.y = Mathf.Clamp(want.y, -0.22f, 0.22f);
                    lean = Vector2.Lerp(lean, want, 1f - Mathf.Exp(-dt * 10f));
                }
                if (g.Hover)
                    modelRoot.localPosition = new Vector3(0f, 0.14f + Mathf.Sin(time * 2.1f + (GetHashCode() & 7)) * 0.05f, 0f);

                float stunWobble = Stun > 0f ? Mathf.Sin(time * 30f) * 12f : 0f;
                modelRoot.localRotation = Quaternion.Euler(lean.x * Mathf.Rad2Deg, stunWobble, lean.y * Mathf.Rad2Deg);

                if (Belly > 0.001f || modelRoot.localScale.x != 1f)
                {
                    Belly = Mathf.Max(0f, Belly - dt * 2.5f);
                    float k = 1f + Belly * (0.14f + 0.04f * Mathf.Sin(time * 9f));
                    modelRoot.localScale = new Vector3(k, 1f + Belly * 0.03f, k);
                }
            }

            // Footsteps
            if (moving && !string.IsNullOrEmpty(g.Steps) && onFloor)
            {
                float cycle = anim != null ? anim.RunLength : 0.75f;
                int before = Mathf.FloorToInt(gaitPhase * 2f);
                gaitPhase += dt * pace / Mathf.Max(0.2f, cycle);
                if (Mathf.FloorToInt(gaitPhase * 2f) != before) StepDue = g.Steps;
            }

            if (shieldArc != null) shieldArc.gameObject.SetActive(ShieldT > 0f);
            if (statusRing != null)
            {
                if (Invuln > 0f)
                {
                    statusRing.gameObject.SetActive(true);
                    Color rc = new Color(0.96f, 0.90f, 0.72f, 0.55f + 0.35f * Mathf.Sin(time * 12f));
                    statusRing.startColor = statusRing.endColor = rc;
                }
                else if (Stun > 0f)
                {
                    statusRing.gameObject.SetActive(true);
                    statusRing.startColor = statusRing.endColor = new Color(1.0f, 0.85f, 0.20f, 0.9f);
                }
                else statusRing.gameObject.SetActive(false);
            }
        }

        void BuildRings()
        {
            if (modelRoot == null) return;
            float r0 = R / HeroDb.M;
            statusRing = Prim.Line(modelRoot, Color.white, 0.08f, true, false);
            Prim.Circle(statusRing, Vector3.zero, r0 * 1.65f, 0.03f, 32);
            statusRing.gameObject.SetActive(false);

            var sh = new GameObject("FeltShield").transform;
            sh.SetParent(modelRoot, false);
            Prim.Make(PrimitiveType.Cube, sh, new Vector3(0f, 0.55f, r0 * 1.85f), new Vector3(r0 * 2.4f, 0.65f, 0.08f),
                new Color(Hero.Color.r, Hero.Color.g, Hero.Color.b, 0.7f), shadows: false);
            sh.gameObject.SetActive(false);
            shieldArc = sh;
        }

        public static Transform BuildHeroVisual(Hero h, int team, float r0, Transform parent, out GlbAnimator outAnim)
        {
            outAnim = null;
            var holder = new GameObject("Model").transform;
            holder.SetParent(parent, false);
            holder.localScale = Vector3.one * HeroDb.M;

            var m = new GameObject("Root").transform;
            m.SetParent(holder, false);

            if (System.Environment.GetEnvironmentVariable("OTUKEN_NO_HEROES") != "1")
            {
                var glb = GlbLoader.Instantiate("Heroes/" + (h.Model ?? h.Key), m, 2);
                if (glb != null)
                {
                    glb.transform.localScale = Vector3.one / HeroDb.M;
                    outAnim = glb.GetComponent<GlbAnimator>();
                    SpringCloth.Attach(glb);
                    return holder;
                }
            }

            // Procedural fallback stand-in
            Color hc = h.Color;
            Color tc = HeroDb.TeamColor[Mathf.Clamp(team, 0, HeroDb.TeamColor.Length - 1)];
            Color body = Color.Lerp(hc, new Color(0.09f, 0.11f, 0.16f), 0.45f);
            Color bone = new Color(0.94f, 0.90f, 0.82f);
            Color steel = new Color(0.82f, 0.84f, 0.88f);
            Color wood = new Color(0.36f, 0.24f, 0.14f);

            Prim.Make(PrimitiveType.Capsule, m, new Vector3(0f, 0.42f, 0f), new Vector3(r0 * 1.7f, 0.4f, r0 * 1.7f), body);
            Prim.Make(PrimitiveType.Cylinder, m, new Vector3(0f, 0.42f, 0f), new Vector3(r0 * 1.75f, 0.035f, r0 * 1.75f), tc);
            Prim.Make(PrimitiveType.Sphere, m, new Vector3(0f, 0.92f, 0f), Vector3.one * (r0 * 1.25f), hc);

            switch (h.Kit)
            {
                case KitId.Tank:
                    if (h.Mark == "eye")
                    {
                        Prim.Make(PrimitiveType.Sphere, m, new Vector3(0f, 0.95f, r0 * 0.5f), Vector3.one * 0.22f, bone);
                        Prim.Make(PrimitiveType.Cylinder, m, new Vector3(r0 * 1.05f, 0.5f, r0 * 0.85f), new Vector3(0.12f, 0.38f, 0.12f), wood, new Vector3(80f, 0f, 0f));
                    }
                    else
                    {
                        Prim.Make(PrimitiveType.Cube, m, new Vector3(r0 * 1.05f, 0.5f, r0 * 0.75f), new Vector3(0.06f, 0.05f, 0.75f), steel);
                        Prim.Make(PrimitiveType.Cylinder, m, new Vector3(-r0 * 1.0f, 0.52f, r0 * 0.55f), new Vector3(r0 * 1.7f, 0.035f, r0 * 1.7f), hc, new Vector3(90f, -25f, 0f));
                    }
                    break;
                case KitId.Wolf:
                    Prim.Make(PrimitiveType.Cube, m, new Vector3(0f, 0.88f, r0 * 0.8f), new Vector3(0.13f, 0.11f, 0.24f), hc);
                    break;
                case KitId.Archer:
                    Prim.Make(PrimitiveType.Cylinder, m, new Vector3(r0 * 1.0f, 0.6f, r0 * 0.55f), new Vector3(0.035f, 0.36f, 0.035f), hc);
                    break;
                case KitId.Healer:
                    Prim.Make(PrimitiveType.Cube, m, new Vector3(r0 * 1.35f, 0.72f, -r0 * 0.55f), new Vector3(0.55f, 0.035f, 0.24f), hc, new Vector3(0f, -25f, 18f));
                    Prim.Make(PrimitiveType.Cube, m, new Vector3(-r0 * 1.35f, 0.72f, -r0 * 0.55f), new Vector3(0.55f, 0.035f, 0.24f), hc, new Vector3(0f, 25f, -18f));
                    break;
            }
            return holder;
        }
    }
}
