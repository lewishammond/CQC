using UnityEngine;

namespace CQC.Game.PowerUps.Presentation
{
    /// <summary>The buoy-ring hologram look for a power-up spawner.</summary>
    public sealed class PowerUpBuoyView : MonoBehaviour, IPowerUpSpawnerView
    {
        public void Configure(Sprite icon, Color tint) { }

        public void ShowReady(bool instant) { }

        public void PlayCollected(Vector2 shipPosition) { }

        public void SetRecharge01(float t) { }
    }
}
