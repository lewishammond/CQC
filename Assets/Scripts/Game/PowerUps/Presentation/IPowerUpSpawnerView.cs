using UnityEngine;

namespace CQC.Game.PowerUps.Presentation
{
    /// <summary>
    /// What a power-up spawner shows in the world. Gameplay (the spawner) only talks to this, so the look can change
    /// without touching pickup logic. Put an implementation on the spawner's prefab.
    /// </summary>
    public interface IPowerUpSpawnerView
    {
        /// <summary>Sets the effect's icon and tint. Called once when the spawner starts.</summary>
        void Configure(Sprite icon, Color tint);

        /// <summary>The pickup is available again. <paramref name="instant"/> snaps to ready (match start) instead of powering on.</summary>
        void ShowReady(bool instant);

        /// <summary>A ship collected the pickup at <paramref name="shipPosition"/>.</summary>
        void PlayCollected(Vector2 shipPosition);

        /// <summary>Respawn progress while recharging, 0 just collected to 1 about to be ready.</summary>
        void SetRecharge01(float t);
    }
}
