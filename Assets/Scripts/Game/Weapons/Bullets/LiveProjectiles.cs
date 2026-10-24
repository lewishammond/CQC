using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>A shot in flight, read-only; for anything that needs to know what is coming at it (e.g. AI dodging).</summary>
    public interface IProjectileInfo
    {
        Vector2 Position { get; }
        Vector2 Velocity { get; }

        /// <summary>The ship that fired it; null when unknown.</summary>
        GameObject Owner { get; }

        /// <summary>Direct-hit damage if it landed now, after its damage-over-lifetime falloff.</summary>
        float Damage { get; }

        /// <summary>Splash radius around its impact point, metres; 0 = direct contact only.</summary>
        float AreaRadius { get; }

        /// <summary>Seconds until it expires.</summary>
        float SecondsLeft { get; }
    }

    /// <summary>Every projectile currently in flight. Bullets add themselves when fired and leave when they expire or hit.</summary>
    [AutoStaticsCleanup]
    public static partial class LiveProjectiles
    {
        private static readonly List<IProjectileInfo> s_All = new(256);

        public static IReadOnlyList<IProjectileInfo> All => s_All;

        internal static void Add(IProjectileInfo projectile)
        {
            if (!s_All.Contains(projectile))
                s_All.Add(projectile);
        }

        internal static void Remove(IProjectileInfo projectile) => s_All.Remove(projectile);
    }
}
