using System;
using Otuken.Core;

namespace Otuken.UI
{
    /// <summary>
    /// Turns per-frame device input into one <see cref="PlayerCommand"/> per simulation tick. Look is integrated
    /// every frame; button rising edges are collected between ticks so a press shorter than a tick is never lost.
    /// Plain C# (no devices) so the mapping is tested in EditMode.
    /// </summary>
    public sealed class CommandBuilder
    {
        /// <summary>Radians per pixel of mouse motion (Godot parity).</summary>
        public const float MouseLook = 0.0024f;
        /// <summary>Radians per virtual (720-row canvas) pixel of swipe.</summary>
        public const float TouchLook = 0.0055f;
        /// <summary>Radians per second at full gamepad stick deflection.</summary>
        public const float StickLook = 3.2f;

        public float Yaw { get; private set; }
        public float Pitch { get; private set; }
        public float Sensitivity = 1f;
        public bool InvertY;
        public bool Synced { get; private set; }

        uint _sequence;
        CommandButtons _pressed, _lastHeld;

        /// <summary>Take the unit's current view (on spawn, hero change, after a pause) so the camera does not jump.</summary>
        public void Sync(float yaw, float pitch)
        {
            Yaw = WrapPi(yaw);
            Pitch = ClampPitch(pitch);
            Synced = true;
        }

        public void Unsync() => Synced = false;

        /// <summary>
        /// Turn the view. <paramref name="dx"/> right and <paramref name="dy"/> up, already in "look units": pixels for
        /// the mouse, virtual pixels for touch. <paramref name="radPerUnit"/> is <see cref="MouseLook"/> or
        /// <see cref="TouchLook"/>.
        /// </summary>
        public void Look(float dx, float dy, float radPerUnit)
        {
            float k = radPerUnit * Sensitivity;
            Yaw = WrapPi(Yaw + dx * k);
            Pitch = ClampPitch(Pitch + dy * k * (InvertY ? -1f : 1f));
        }

        /// <summary>Gamepad stick look: deflection (−1..1) for <paramref name="dt"/> seconds.</summary>
        public void LookStick(float x, float y, float dt) => Look(x * StickLook * dt, y * StickLook * dt, 1f);

        /// <summary>Record this frame's held buttons; rising edges are kept until the next <see cref="Build"/>.</summary>
        public void Frame(CommandButtons held)
        {
            _pressed |= held & ~_lastHeld;
            _lastHeld = held;
        }

        /// <summary>A one-shot press from a tap (touch buttons, UI).</summary>
        public void Press(CommandButtons b) => _pressed |= b;

        /// <summary>The command for this tick. Clears the collected edges and bumps the sequence.</summary>
        public PlayerCommand Build(float moveX, float moveY, CommandButtons held)
        {
            float len = MathF.Sqrt(moveX * moveX + moveY * moveY);
            if (len > 1f) { moveX /= len; moveY /= len; }
            var cmd = new PlayerCommand
            {
                Sequence = ++_sequence,
                MoveX = moveX,
                MoveY = moveY,
                Yaw = Yaw,
                Pitch = Pitch,
                Held = held | _pressed,     // a tap that already lifted still counts as held for its tick
                Pressed = _pressed,
            };
            _pressed = CommandButtons.None;
            return cmd;
        }

        /// <summary>Drop collected edges (pause, menus) so nothing fires on resume.</summary>
        public void ClearEdges()
        {
            _pressed = CommandButtons.None;
            _lastHeld = CommandButtons.None;
        }

        public static float ClampPitch(float p) =>
            p > WorldConst.PitchLimit ? WorldConst.PitchLimit : (p < -WorldConst.PitchLimit ? -WorldConst.PitchLimit : p);

        public static float WrapPi(float a)
        {
            const float Tau = MathF.PI * 2f;
            a %= Tau;
            if (a > MathF.PI) a -= Tau;
            else if (a < -MathF.PI) a += Tau;
            return a;
        }
    }
}
