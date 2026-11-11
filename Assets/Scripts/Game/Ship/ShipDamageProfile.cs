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

        [Header("Loose Rocks")]
        [Tooltip("A loose (movable) rock at least this many times the ship's mass hits as hard as a wall. Lighter rocks deal proportionally less. Static walls are unaffected.")]
        [SerializeField, Min(0.01f)] internal float fullDamageMassRatio = 2f;
        [Tooltip("Share of wall damage the lightest rocks still deal, so a pebble at full speed still chips the hull.")]
        [SerializeField, Range(0f, 1f)] internal float minRockDamageMultiplier = 0.15f;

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
        [Tooltip("Seconds the ship ignores further wall and ram damage after a crash, so one crash can't count several times. Bullets and explosions always land.")]
        [SerializeField, Min(0f)] internal float hitInvulnerability = 0.2f;

        [Header("Regeneration")]
        [Tooltip("Seconds without taking damage before health starts coming back.")]
        [SerializeField, Min(0f)] internal float regenDelay = 4f;
        [Tooltip("Health restored per second once regeneration starts. 0 = no regeneration.")]
        [SerializeField, Min(0f)] internal float regenPerSecond;

        [Header("Shields")]
        [Tooltip("Charge that soaks bullet and explosion damage before the hull does; a hit bigger than what's left spills over onto the hull. Walls and rams ignore shields. 0 = no shields.")]
        [SerializeField, Min(0f)] internal float shieldCapacity = 25f;
        [Tooltip("Seconds without a hit before a dented (not broken) shield starts refilling.")]
        [SerializeField, Min(0f)] internal float shieldRechargeDelay = 2.5f;
        [Tooltip("Charge restored per second while a dented shield refills.")]
        [SerializeField, Min(0f)] internal float shieldRechargePerSecond = 10f;
        [Tooltip("Seconds a broken shield stays down, recharging in the background, before it comes back online at full charge. Hits don't delay it.")]
        [SerializeField, Min(0.1f)] internal float shieldRebootTime = 6f;

        public float StartingHealth => startingHealth;
        public float ShieldCapacity => shieldCapacity;
    }
}
