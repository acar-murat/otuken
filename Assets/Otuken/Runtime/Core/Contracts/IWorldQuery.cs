using System;
using System.Collections.Generic;
using UnityEngine;

namespace Otuken.Core
{
    /// <summary>A crater dug into the ground.</summary>
    public struct CraterInfo
    {
        public float X, Z, RadiusFlat;
        public CraterInfo(float x, float z, float radiusFlat) { X = x; Z = z; RadiusFlat = radiusFlat; }
    }

    /// <summary>
    /// The physical world of the current map. Implemented by World; used by Gameplay (movement, projectiles,
    /// abilities), AI (paths, sight) and Net (replaying craters on clients).
    /// </summary>
    public interface IWorldQuery
    {
        MapInfo Map { get; }
        bool IsReady { get; }                      // terrain built and first nav mesh baked

        float GroundHeight(float x, float z);      // with craters
        float BaseHeight(float x, float z);        // untouched ground (craters ignored)
        bool LineOfSight(Vector3 from, Vector3 to);
        bool Raycast(Vector3 origin, Vector3 direction, float maxDistance, out Vector3 point, out Vector3 normal);
        Vector3 ClampToField(Vector3 p, float radius);

        /// <summary>Dig a crater (sphere cut capped at 1.2 m below base ground). Authority only; raises Dug.</summary>
        void Dig(float x, float z, float radiusFlat);
        event Action<CraterInfo> Dug;

        /// <summary>Bumped each time the nav mesh finishes a (re)bake; bots re-path when it changes.</summary>
        int NavVersion { get; }
        bool FindPath(Vector3 from, Vector3 to, List<Vector3> corners);
        bool SnapToNav(Vector3 p, float maxDistance, out Vector3 snapped);

        /// <summary>Spawn point for a team slot, on the ground.</summary>
        Vector3 SpawnPoint(int team, int slot);
    }

    /// <summary>Loads hero and prop models (glTFast, prefabs). Implemented by World.</summary>
    public interface IModelLibrary
    {
        /// <summary>Creates the visual for a hero under parent (never null: a placeholder if the model is missing).</summary>
        IHeroVisual SpawnHero(HeroDefinition hero, Transform parent, Color teamColor);
    }

    /// <summary>A hero's visible body. Gameplay drives it every frame; it never affects rules.</summary>
    public interface IHeroVisual
    {
        GameObject Root { get; }
        void SetLocomotion(float speed, bool grounded, float yaw, float pitch);
        void PlayAttack(AbilitySlot slot);
        void SetGhost(bool hidden, bool sunk);
        void SetDisguise(HeroDefinition shape, Color color);   // null = own shape
        void SetTeamColor(Color color);
        void PlayDeath();
        void Revive();
    }
}
