using Otuken.Core;

namespace Otuken.AI
{
    /// <summary>
    /// The <see cref="IBotController"/> implementation. App registers one instance; Gameplay attaches each bot unit
    /// with its <see cref="BotProfile"/> (Gameplay also applies the profile's DamageMul to the bot's Combatant).
    /// Brains think every 3rd tick staggered by unit index (20 Hz) and repeat move/fire/alt in between.
    /// </summary>
    public sealed class BotController : IBotController
    {
        readonly BotBrain[] _brains = new BotBrain[Combatant.MaxUnits];

        public void Attach(IUnit unit, BotProfile profile)
        {
            if (unit == null || unit.Index < 0 || unit.Index >= _brains.Length) return;
            var b = _brains[unit.Index];
            if (b != null && b.Unit == unit) b.Profile = profile;   // difficulty change keeps the brain's state
            else _brains[unit.Index] = new BotBrain(unit, profile);
        }

        public void Detach(IUnit unit)
        {
            if (unit == null || unit.Index < 0 || unit.Index >= _brains.Length) return;
            if (_brains[unit.Index] != null && _brains[unit.Index].Unit == unit) _brains[unit.Index] = null;
        }

        public void Reset()
        {
            for (int i = 0; i < _brains.Length; i++) _brains[i] = null;
        }

        public void Tick(int tick, float dt, IMatchView match)
        {
            if (match == null || match.Units == null) return;
            for (int i = 0; i < _brains.Length; i++)
            {
                var b = _brains[i];
                if (b == null) continue;
                if (BotMath.IsThinkTick(tick, i)) b.Think(match);
                else b.Repeat();
            }
        }

        public bool TryGetCommand(IUnit unit, out PlayerCommand cmd)
        {
            var b = unit != null && unit.Index >= 0 && unit.Index < _brains.Length ? _brains[unit.Index] : null;
            if (b == null || b.Unit != unit)
            {
                cmd = default;
                return false;
            }
            cmd = b.Command;
            return true;
        }

        /// <summary>The brain driving a unit (debug overlays, tests), or null.</summary>
        public BotBrain BrainOf(IUnit unit)
            => unit != null && unit.Index >= 0 && unit.Index < _brains.Length ? _brains[unit.Index] : null;
    }
}
