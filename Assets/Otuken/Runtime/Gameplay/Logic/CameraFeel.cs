using System;
using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Local, cosmetic camera feel state (SPEC 4.6): trauma shake, FOV kick, viewmodel kick and melee swing.
    /// Never touches simulation state or global time; stepped with the render frame's delta.
    /// </summary>
    public sealed class CameraFeel
    {
        public float Trauma;        // 0..1, shake = trauma^2
        public float Kick;          // viewmodel kick, 1 per ranged shot
        public float Swing;         // melee swing, 1 per swing
        public float FovKick;       // degrees above base, never past FeelDefaults.FovKickMax
        float _fovFrom, _fovT = 1f;

        public float ShakeAmount => Trauma * Trauma;

        public void AddTrauma(float amount)
        {
            Trauma += amount;
            if (Trauma > 1f) Trauma = 1f;
            if (Trauma < 0f) Trauma = 0f;
        }

        public void Shot() => Kick = 1f;
        public void MeleeSwing() => Swing = 1f;

        /// <summary>Kick the FOV up by degrees, then ease back over FovKickReturn seconds. Capped at +8 degrees.</summary>
        public void KickFov(float degrees)
        {
            _fovFrom = Math.Min(FeelDefaults.FovKickMax, Math.Max(FovKick, degrees));
            FovKick = _fovFrom;
            _fovT = 0f;
        }

        public void Step(float dt)
        {
            Trauma = Math.Max(0f, Trauma - FeelDefaults.TraumaDecayPerSecond * dt);
            Kick = Math.Max(0f, Kick - FeelDefaults.ViewKickDecay * dt);
            Swing = Math.Max(0f, Swing - FeelDefaults.MeleeSwingDecay * dt);
            if (_fovT < 1f)
            {
                _fovT = Math.Min(1f, _fovT + dt / FeelDefaults.FovKickReturn);
                FovKick = _fovFrom * (1f - _fovT);
            }
        }

        public float Fov(float baseFov) => baseFov + Math.Min(FovKick, FeelDefaults.FovKickMax);

        /// <summary>Viewmodel offset: back along the view by ViewKickZ x kick, pitch up ViewKickPitch x kick.</summary>
        public float KickBack => FeelDefaults.ViewKickZ * Kick;
        public float KickPitch => FeelDefaults.ViewKickPitch * Kick;
        public float SwingAngle => FeelDefaults.MeleeSwingAmplitude * MathF.Sin(MathF.PI * Swing);
    }
}
