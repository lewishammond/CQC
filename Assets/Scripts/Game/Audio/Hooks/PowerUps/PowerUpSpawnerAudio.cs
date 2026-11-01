using CQC.Game.PowerUps;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>Sounds for a power-up buoy in the arena. Put it on the buoy prefab (next to the PowerUpSpawner).</summary>
    public sealed class PowerUpSpawnerAudio : MonoBehaviour
    {
        [Tooltip("The buoy has recharged and a new power-up is ready.")]
        [SerializeField] private SoundCue ready;
        [Tooltip("A ship flew through and took the power-up.")]
        [SerializeField] private SoundCue collected;

        private PowerUpSpawner m_Spawner;

        private void Awake() => m_Spawner = GetComponentInChildren<PowerUpSpawner>(true);

        private void OnEnable()
        {
            if (m_Spawner == null)
                return;
            m_Spawner.BecameReady += OnReady;
            m_Spawner.Collected += OnCollected;
        }

        private void OnDisable()
        {
            if (m_Spawner == null)
                return;
            m_Spawner.BecameReady -= OnReady;
            m_Spawner.Collected -= OnCollected;
        }

        private void OnReady() => Sound.Player.Play(ready, transform, this);
        private void OnCollected(ShipPowerUps _) => Sound.Player.Play(collected, transform, this);
    }
}
