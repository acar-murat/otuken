using Otuken.Core;

namespace Otuken.Gameplay
{
    /// <summary>
    /// Coyote time and the press buffer (SPEC 4.6). Simulation, not feel: host and clients run the same values.
    /// Jump has its own slot; alt, skill, skill2 and ult share one slot where the newest press wins.
    /// </summary>
    public sealed class InputBuffer
    {
        public float CoyoteTime = FeelDefaults.CoyoteTime;
        public float BufferTime = FeelDefaults.InputBuffer;

        float _lastGrounded = -99f, _jumpAt = -99f, _slotAt = -99f;
        AbilitySlot _slot;
        bool _hasSlot;

        public void Reset()
        {
            _lastGrounded = _jumpAt = _slotAt = -99f;
            _hasSlot = false;
        }

        /// <summary>Store this tick's rising edges. Several presses in one command: the later slot in Ult..Alt order wins.</summary>
        public void Record(in PlayerCommand cmd, float now)
        {
            if (cmd.WasPressed(CommandButtons.Jump)) _jumpAt = now;
            if (cmd.WasPressed(CommandButtons.Ult)) Store(AbilitySlot.Ult, now);
            else if (cmd.WasPressed(CommandButtons.Skill2)) Store(AbilitySlot.Skill2, now);
            else if (cmd.WasPressed(CommandButtons.Skill1)) Store(AbilitySlot.Skill1, now);
            else if (cmd.WasPressed(CommandButtons.Alt)) Store(AbilitySlot.Alt, now);
        }

        void Store(AbilitySlot s, float now)
        {
            _slot = s;
            _slotAt = now;
            _hasSlot = true;
        }

        public void SetGrounded(bool grounded, float now)
        {
            if (grounded) _lastGrounded = now;
        }

        /// <summary>On the floor, or left it no more than CoyoteTime ago (and has not jumped since).</summary>
        public bool MayJump(bool grounded, float now) => grounded || now - _lastGrounded <= CoyoteTime;

        public bool JumpWanted(float now) => now - _jumpAt <= BufferTime;

        public void ConsumeJump()
        {
            _jumpAt = -99f;
            _lastGrounded = -99f;    // no second jump from the same coyote window
        }

        public bool Pending(float now, out AbilitySlot slot)
        {
            slot = _slot;
            if (_hasSlot && now - _slotAt > BufferTime) _hasSlot = false;
            return _hasSlot;
        }

        public void ConsumeSlot() => _hasSlot = false;
    }
}
