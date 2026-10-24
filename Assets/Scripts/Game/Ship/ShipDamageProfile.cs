using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// How much punishment a ship takes. Wall and ram damage scale with impact speed in units/second.
    /// Edit through the custom inspector: feel sliders up top, at-a-glance numbers and damage graphs, raw stats below.
    /// </summary>
    [CreateAssetMenu(fileName = "Ship Damage-Health", menuName = "CQC/Ship/Health Profile", order = -976)]
    public class ShipDamageProfile : ScriptableObject
    {
        [Header("Health")]
        [Tooltip("Health the ship spawns with.")]
        [SerializeField, Min(1f)] internal float startingHealth = 100f;

        [Header("Walls")]
        [Tooltip("Hits slower than this (units/second) deal no damage, so scrapes and gentle bumps are free.")]
        [SerializeField, Min(0f)] internal float safeImpactSpeed = 3f;
        [Tooltip("Damage dealt per unit/second of impact speed above the safe speed.")]
        [SerializeField, Min(0f)] internal float wallDamagePerSpeed = 4f;
        [Tooltip("A single wall or ram hit dealing at least this much damage (before resistance) explodes the ship instantly, whatever its health. 0 = off.")]
        [SerializeField, Min(0f)] internal float criticalWallDamage = 60f;

        [Header("Resistance")]
        [Tooltip("Share of all incoming damage ignored. 0.25 = takes 75% damage.")]
        [SerializeField, Range(0f, 0.9f)] internal float damageResistance;

        [Header("Sources")]
        [Tooltip("Damage multiplier for hitting another ship, on top of the wall damage for that speed.")]
        [SerializeField, Min(0f)] internal float ramDamageMultiplier = 0.75f;
        [Tooltip("Multiplier on damage from bullets.")]
        [SerializeField, Min(0f)] internal float bulletDamageMultiplier = 1f;
        [Tooltip("Multiplier on splash damage from explosive weapons.")]
        [SerializeField, Min(0f)] internal float explosionDamageMultiplier = 1f;

        [Header("Grace")]
        [Tooltip("Seconds the ship ignores damage after taking a hit, so one crash can't count several times.")]
        [SerializeField, Min(0f)] internal float hitInvulnerability = 0.2f;

        [Header("Regeneration")]
        [Tooltip("Seconds without taking damage before health starts coming back.")]
        [SerializeField, Min(0f)] internal float regenDelay = 4f;
        [Tooltip("Health restored per second once regeneration starts. 0 = no regeneration.")]
        [SerializeField, Min(0f)] internal float regenPerSecond;

        public float StartingHealth => startingHealth;
    }
}
