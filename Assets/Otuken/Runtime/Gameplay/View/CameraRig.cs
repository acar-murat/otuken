using UnityEngine;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// The local player's camera (SPEC 4.5) plus local feel (SPEC 4.6): first person at the eye or the right-shoulder
    /// third-person view, trauma shake, FOV kick and the first-person viewmodel kick/swing/bob. Everything here is
    /// cosmetic and local: it reads the sim and the event hub, never writes rules state, never changes time.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    public sealed class CameraRig : MonoBehaviour
    {
        const float ShoulderRight = 0.666f, ShoulderUp = 0.259f, ShoulderBack = 2.775f, MinBack = 0.3f, EaseOut = 4f;
        const float MaxShakeAngle = 0.06f;   // radians at trauma 1, about Godot's strongest shake

        /// <summary>Parent for the first-person arms (authored per hero; World/Vfx may fill it). Hidden when dead.</summary>
        public Transform Viewmodel;
        public bool ThirdPerson = true;

        public readonly CameraFeel Feel = new CameraFeel();
        MatchSim _sim;
        Camera _cam;
        float _back = ShoulderBack, _bobT;
        bool _wasDashing;
        Vector3 _deadPos;

        public void Bind(MatchSim sim)
        {
            if (_sim != null)
            {
                _sim.Events.Hit -= OnHit;
                _sim.Events.FxRequested -= OnFx;
                _sim.Events.AbilityUsed -= OnAbilityUsed;
                _sim.LocalAbility -= OnLocalAbility;
            }
            _sim = sim;
            _cam = GetComponent<Camera>();
            if (_sim == null) return;
            _sim.Events.Hit += OnHit;
            _sim.Events.FxRequested += OnFx;
            _sim.Events.AbilityUsed += OnAbilityUsed;
            _sim.LocalAbility += OnLocalAbility;
            if (Services.TryGet<ISettingsService>(out var st)) ThirdPerson = st.Current.ThirdPerson;
            if (Viewmodel == null)
            {
                Viewmodel = new GameObject("Viewmodel").transform;
                Viewmodel.SetParent(transform, false);
            }
            _cam.fieldOfView = FeelDefaults.FovBase;
            _cam.nearClipPlane = 0.05f;
            _cam.farClipPlane = 700f;
            Services.TryGet<IAudioService>(out var audio);
            audio?.SetListener(transform);
        }

        void OnDestroy() => Bind(null);

        Unit Local => _sim?.LocalUnit as Unit;

        // ---- feel triggers ---------------------------------------------------------------------------------------

        void OnLocalAbility(AbilitySlot slot)
        {
            var u = Local;
            if (u == null) return;
            var a = u.Data(slot);
            if (slot == AbilitySlot.Ult) Feel.KickFov(FeelDefaults.FovKickUlt);
            if (a.Shape == AbilityShape.Melee) Feel.MeleeSwing();
            else if (a.Shape == AbilityShape.Projectile) Feel.Shot();   // own fire adds no trauma (TraumaOwnFire = 0)
        }

        void OnAbilityUsed(AbilityReport r)
        {
            var me = Local;
            if (me == null || r.Slot != AbilitySlot.Ult || r.UnitIndex == me.C.Index) return;
            var who = _sim.AllUnits[r.UnitIndex];
            if (who.C.Team != me.C.Team && SimMath.Dist2D(who.Position, me.Position) <= 14f) Feel.AddTrauma(FeelDefaults.TraumaEnemyUltNear);
        }

        void OnHit(HitEvent e)
        {
            var me = Local;
            if (me != null && e.TargetIndex == me.C.Index && e.Kind != HitKind.OverTime) Feel.AddTrauma(FeelDefaults.TraumaDamageTaken);
        }

        void OnFx(FxCue cue)
        {
            var me = Local;
            if (me == null) return;
            float d = SimMath.Dist2D(cue.Position, me.Position);
            if (cue.Id == FxIds.Shockwave && d <= Mathf.Max(cue.Size, 2f)) Feel.AddTrauma(FeelDefaults.TraumaExplosionNear);
            else if (cue.Id == FxIds.Crater && d <= FeelDefaults.TraumaSlamRange) Feel.AddTrauma(FeelDefaults.TraumaSlamNear);
        }

        // ---- per frame -------------------------------------------------------------------------------------------

        void LateUpdate()
        {
            var u = Local;
            if (u == null || _cam == null) return;
            float dt = Time.deltaTime;
            Feel.Step(dt);
            if (u.Dashing && !_wasDashing) Feel.KickFov(FeelDefaults.FovKickDash);
            _wasDashing = u.Dashing;

            var feet = u.RenderPosition;
            var eye = feet + Vector3.up * WorldConst.EyeHeight;
            float yaw = u.YawRad, pitch = u.PitchRad;
            Vector3 pos;
            var s = u.C.Status;
            bool fp = !ThirdPerson;

            if (!u.C.Alive)
            {
                // Dead: ease to 5 m above the body, pitch -0.9 rad (SPEC 4.5.5).
                var goal = feet + Vector3.up * 5f;
                _deadPos = Vector3.Lerp(_deadPos == Vector3.zero ? eye : _deadPos, goal, Mathf.Min(1f, dt * 2f));
                pos = _deadPos;
                pitch = -0.9f;
                fp = false;
            }
            else if (s.Has(StatusId.Swallowed) && _sim.AllUnits.Count > 0)
            {
                // Swallowed: 4.2 m in front of the giant at 2.6 m, looking at its eye.
                var g = SwallowedBy(u);
                var gf = SimMath.Forward(g != null ? g.YawRad : yaw);
                var gp = g != null ? g.RenderPosition : feet;
                pos = gp + gf * 4.2f + Vector3.up * 2.6f;
                var look = (gp + Vector3.up * WorldConst.EyeHeight) - pos;
                yaw = Mathf.Atan2(look.x, look.z);
                pitch = Mathf.Atan2(look.y, new Vector2(look.x, look.z).magnitude);
                fp = false;
                _deadPos = Vector3.zero;
            }
            else
            {
                _deadPos = Vector3.zero;
                if (fp) pos = eye;
                else
                {
                    var rot = Quaternion.Euler(-pitch * Mathf.Rad2Deg, yaw * Mathf.Rad2Deg, 0f);
                    var pivot = eye + rot * Vector3.right * ShoulderRight + Vector3.up * ShoulderUp;
                    var back = rot * Vector3.back;
                    float want = ShoulderBack;
                    if (_sim.World != null && _sim.World.Raycast(pivot, back, ShoulderBack, out var hit, out _))
                        want = Mathf.Max(MinBack, (hit - pivot).magnitude - 0.2f);
                    _back = want < _back ? want : Mathf.MoveTowards(_back, want, EaseOut * dt);
                    pos = pivot + back * _back;
                }
            }

            // Trauma shake: rotation-led, shake = trauma^2, roll at most 1.5 degrees.
            float k = Feel.ShakeAmount, t = Time.time * 25f;
            float sy = (Mathf.PerlinNoise(t, 0.3f) * 2f - 1f) * MaxShakeAngle * k;
            float sp = (Mathf.PerlinNoise(0.7f, t) * 2f - 1f) * MaxShakeAngle * k;
            float sr = (Mathf.PerlinNoise(t, t * 0.5f) * 2f - 1f) * FeelDefaults.ShakeMaxRollDeg * k;

            transform.SetPositionAndRotation(pos, Quaternion.Euler(-(pitch + sp) * Mathf.Rad2Deg, (yaw + sy) * Mathf.Rad2Deg, sr));
            _cam.fieldOfView = Feel.Fov(FeelDefaults.FovBase);
            UpdateViewmodel(u, fp, dt);
            var body = u.Visual != null ? u.Visual.Root : null;
            if (body != null && body.activeSelf != (!fp || !u.C.Alive)) body.SetActive(!fp || !u.C.Alive);
        }

        Unit SwallowedBy(Unit u)
        {
            int i = u.StatusSrc[(int)StatusId.Swallowed];
            return i >= 0 && i < _sim.AllUnits.Count ? _sim.AllUnits[i] : null;
        }

        /// <summary>Kick z +0.06 x kick and pitch 0.1 x kick; swing 0.9 sin(pi s) about (0.4, 0, 1); bob above 0.5 m/s.</summary>
        void UpdateViewmodel(Unit u, bool fp, float dt)
        {
            if (Viewmodel == null) return;
            bool show = fp && u.C.Alive;
            if (Viewmodel.gameObject.activeSelf != show) Viewmodel.gameObject.SetActive(show);
            if (!show) return;
            float speed = new Vector2(u.Vel.x, u.Vel.z).magnitude;
            var bob = Vector3.zero;
            if (speed > 0.5f && u.Grounded)
            {
                _bobT += dt;
                bob = new Vector3(Mathf.Sin(9f * _bobT) * 0.012f, Mathf.Abs(Mathf.Cos(9f * _bobT)) * 0.014f, 0f);
            }
            Viewmodel.localPosition = bob + new Vector3(0f, 0f, -Feel.KickBack);
            Viewmodel.localRotation = Quaternion.Euler(-Feel.KickPitch * Mathf.Rad2Deg, 0f, 0f)
                                      * Quaternion.AngleAxis(Feel.SwingAngle * Mathf.Rad2Deg, new Vector3(0.4f, 0f, 1f).normalized);
        }
    }
}
