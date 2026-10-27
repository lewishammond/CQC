using CQC.Game.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>One hit a <see cref="ShipHealth"/> took, for feedback such as damage numbers.</summary>
    public readonly struct ShipDamage
    {
        public ShipDamage(float amount, ImpactSource source, Vector2 point, Vector2 direction, bool critical, bool fatal,
            float maxHealth, GameObject instigator = null, bool shielded = false)
        {
            Shielded = shielded;
            Instigator = instigator;
            Amount = amount;
            Source = source;
            Point = point;
            Direction = direction;
            Critical = critical;
            Fatal = fatal;
            MaxHealth = maxHealth;
        }

        /// <summary>Health actually lost, after resistance; shield charge lost when <see cref="Shielded"/>.</summary>
        public float Amount { get; }
        public ImpactSource Source { get; }

        /// <summary>World point the hit landed on.</summary>
        public Vector2 Point { get; }

        /// <summary>Unit direction pointing away from whatever was hit (zero when unknown).</summary>
        public Vector2 Direction { get; }

        /// <summary>A single crash hard enough to explode the ship outright.</summary>
        public bool Critical { get; }

        /// <summary>This hit took the last of the ship's health.</summary>
        public bool Fatal { get; }

        public float MaxHealth { get; }

        /// <summary>The shield soaked this hit, so <see cref="Amount"/> is charge, not health.</summary>
        public bool Shielded { get; }

        /// <summary>Who dealt the hit, e.g. the ship that fired the bullet; null for walls or when unknown.</summary>
        public GameObject Instigator { get; }

        /// <summary>Share of full health this hit took.</summary>
        public float Fraction => MaxHealth > 0f ? Amount / MaxHealth : 0f;
    }
}
