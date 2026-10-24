using System;
using UnityEngine;

namespace CQC.Game.Weapons
{
    /// <summary>Splash damage dealt around a shot's impact point. Off (radius 0) for weapons that need direct contact.</summary>
    [Serializable]
    public class AreaDamageData
    {
        [Tooltip("Splash radius in metres. 0 = no splash; the shot only damages what it touches.")]
        [Min(0f)] public float radius;

        [Tooltip("Damage at the centre of the splash, before falloff and the target's resistances.")]
        [Min(0f)] public float damage = 10f;

        [Tooltip("Damage multiplier across the radius: x = 0 at the centre to 1 at the edge.")]
        public AnimationCurve falloff = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [Tooltip("Whether the splash can hurt the ship that fired it.")]
        public bool damagesOwner = true;

        [Tooltip("Walls between the impact and a ship block the splash.")]
        public bool requireLineOfSight = true;

        public bool IsEnabled => radius > 0f && damage > 0f;

        /// <summary>Splash damage at <paramref name="distance"/> metres from the centre; 0 outside the radius.</summary>
        public float DamageAt(float distance)
        {
            if (!IsEnabled || distance > radius)
                return 0f;
            float scale = falloff != null && falloff.length > 0 ? falloff.Evaluate(distance / radius) : 1f;
            return damage * Mathf.Max(0f, scale);
        }
    }
}
