using System.Collections.Generic;
using UnityEngine;

namespace Otuken.Core
{
    /// <summary>
    /// A hero in a match, as other modules see it. Implemented by Gameplay's unit component.
    /// Read-only for everyone except Gameplay; change state through Gameplay (or IAbilityContext).
    /// </summary>
    public interface IUnit
    {
        int Index { get; }                 // stable seat index for the whole match (0..15)
        Combatant State { get; }           // rules state: team, pools, statuses, ult, stats
        HeroDefinition Hero { get; }
        string DisplayName { get; }
        bool IsHuman { get; }
        bool IsLocal { get; }              // the player on this device
        bool IsBot { get; }

        Transform Transform { get; }
        Vector3 Position { get; }          // feet
        Vector3 Velocity { get; }
        float Yaw { get; }                 // radians, Unity convention (0 = +Z)
        float Pitch { get; }               // radians, +up
        float Radius { get; }              // capsule radius
        Vector3 Eye { get; }               // feet + 1.62
        Vector3 Chest { get; }             // feet + 1.15
        Vector3 AimDirection { get; }      // unit vector from yaw and pitch

        bool IsDashing { get; }
        float Cooldown(AbilitySlot slot);  // seconds left
    }

    /// <summary>Spatial queries over the units of the running match. Implemented by Gameplay.</summary>
    public interface IUnitQuery
    {
        IReadOnlyList<IUnit> Units { get; }
        IUnit LocalUnit { get; }

        /// <summary>Living foes of <paramref name="of"/> within radius (2D) of center. Clears results first.</summary>
        void FoesIn(IUnit of, Vector3 center, float radius, List<IUnit> results);

        /// <summary>Living allies of <paramref name="of"/> (itself included) within radius (2D) of center.</summary>
        void AlliesIn(IUnit of, Vector3 center, float radius, List<IUnit> results);

        /// <summary>The living unit nearest the caster's aim line within range and half-angle cone, or null.</summary>
        IUnit Pick(IUnit caster, bool foes, float range, float halfAngle, bool needLineOfSight);

        int CountNear(IUnit of, float radius, bool foes, float belowHealthFraction = 2f);
    }
}
