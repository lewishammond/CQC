using UnityEngine;
using UnityEngine.AddressableAssets;

namespace CQC.Game.Ship
{
    /// <summary>
    /// What every ship's death, respawn and shield effects use unless a ship overrides it, so a new ship needs no setup.
    /// Assigned once on the <see cref="ShipLifecycleFxGlobalSettings"/> in Game.unity.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipLifecycleFxSettings", menuName = "CQC/Ship/Juice/Ship Lifecycle FX Settings")]
    public sealed class ShipLifecycleFxSettings : ScriptableObject
    {
        public ShipDeathJuice deathJuice;
        public ShipRespawnJuice respawnJuice;
        public ShipShieldJuice shieldJuice;
        public ShipHitJuice hitJuice;

        [Tooltip("Pooled blast for the death chain and burst, e.g. BulletExplosion.")]
        public AssetReferenceGameObject explosionPrefab;

        [Tooltip("Particle spawner for debris, embers and respawn sparks.")]
        public AssetReferenceGameObject particleSpawnerPrefab;

        [Header("Camera shake source added to ships that have none")]
        [Min(1), Tooltip("Cinemachine impulse channel; split-screen cameras listen on it.")] public int impulseChannel = 1;
        [Min(0.01f)] public float impulseDuration = 0.35f;
        [Min(0f), Tooltip("Cameras this far away, in metres, barely feel it.")] public float impulseDissipationDistance = 25f;
    }
}
