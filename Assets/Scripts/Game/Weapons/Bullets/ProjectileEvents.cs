using System;
using CQC.Game.Physics;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>What a projectile hit, for feedback (sound, VFX, rumble) listeners.</summary>
    public readonly struct ProjectileHit
    {
        public ProjectileHit(Vector2 point, GameObject instigator, GameObject struck, bool struckDamageable, float damage, GameObject projectile,
            ImpactSurface surface = ImpactSurface.Solid)
        {
            Surface = surface;
            Point = point;
            Instigator = instigator;
            Struck = struck;
            StruckDamageable = struckDamageable;
            Damage = damage;
            Projectile = projectile;
        }

        public Vector2 Point { get; }
        /// <summary>The ship that fired; null when unknown.</summary>
        public GameObject Instigator { get; }
        /// <summary>The object hit (ship, prop, asteroid...).</summary>
        public GameObject Struck { get; }
        /// <summary>True when the struck object takes impacts (ships, destructible props).</summary>
        public bool StruckDamageable { get; }
        public float Damage { get; }
        /// <summary>The bullet that hit, so listeners can read per-bullet settings from its prefab.</summary>
        public GameObject Projectile { get; }
        /// <summary>What the shot landed on: a ship's hull or shield, or something solid.</summary>
        public ImpactSurface Surface { get; }
    }

    /// <summary>
    /// Global projectile notifications. Bullets are pooled and anonymous, so listeners filter by
    /// <see cref="ProjectileHit.Instigator"/> rather than subscribing per bullet.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class ProjectileEvents
    {
        public static event Action<ProjectileHit> Hit;

        /// <summary>A shot ran out of lifetime without hitting anything. Args: position, instigator, the bullet.</summary>
        public static event Action<Vector2, GameObject, GameObject> Expired;

        internal static void RaiseHit(in ProjectileHit hit) => Hit?.Invoke(hit);
        internal static void RaiseExpired(Vector2 position, GameObject instigator, GameObject projectile) => Expired?.Invoke(position, instigator, projectile);
    }
}
