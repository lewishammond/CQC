using UnityEngine;

namespace CQC.Game.PowerUps
{
    /// <summary>
    /// Shared timing for power-up spawners. Spawners that point at the same profile share its respawn time and start
    /// rules; a spawner without a profile uses its own fields.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/Power-Ups/Spawner Profile", fileName = "PowerUpSpawnerProfile")]
    public sealed class PowerUpSpawnerProfile : ScriptableObject
    {
        [Tooltip("Seconds from a pickup until it is ready again.")]
        [Min(0f)] public float respawnSeconds = 15f;
        [Tooltip("Ready to collect when the match starts. Untick to wait Initial Delay first.")]
        public bool startReady = true;
        [Tooltip("Seconds before the first pickup when Start Ready is off. 0 waits one full respawn time.")]
        [Min(0f)] public float initialDelay;
    }
}
