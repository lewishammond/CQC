using UnityEngine;

namespace CQC.Game.PowerUps.Presentation
{
    /// <summary>Every tunable of the power-up buoy's look. Shared by all buoys; edit the asset in Assets/Data/PowerUps.</summary>
    [CreateAssetMenu(menuName = "CQC/Power-Ups/Power-Up Juice", fileName = "PowerUpJuice")]
    public sealed class PowerUpJuice : ScriptableObject
    {
        [Header("Idle")]
        [Tooltip("Hologram brightness while ready (HDR multiplier; above 1 blooms).")]
        public float idleEmission = 3f;
        [Tooltip("Seconds between the small glitch blips that catch the eye while ready. 0 turns them off.")]
        public float idleBlipInterval = 2.5f;
        public float idleBlipDuration = 0.12f;
        [Range(0f, 1f)] public float idleBlipGlitch = 0.5f;

        [Header("Collect (smash)")]
        [Tooltip("Glitch + flash burst before the picture collapses.")]
        public float smashBurstDuration = 0.1f;
        public float smashEmission = 9f;
        [Tooltip("CRT switch-off: full picture to line to dot.")]
        public float switchOffDuration = 0.32f;
        public float shockwaveDuration = 0.45f;
        public float shockwaveStartRadius = 0.6f;
        public float shockwaveEndRadius = 2.6f;
        public float shockwaveThickness = 0.12f;
        [Tooltip("Shockwave brightness (HDR multiplier).")]
        public float shockwaveEmission = 4f;

        [Header("Recharging")]
        [Range(0f, 1f), Tooltip("Frame alpha while recharging (icon hidden).")]
        public float rechargeFrameAlpha = 0.25f;
        public float rechargeEmission = 1.2f;
        [Tooltip("Countdown arc radius around the buoy, in world units.")]
        public float arcRadius = 1.55f;
        public float arcThickness = 0.07f;
        [Range(0f, 1f)] public float arcAlpha = 0.8f;
        public float arcEmission = 1.5f;

        [Header("Respawn")]
        [Tooltip("CRT switch-on: dot to line to full picture.")]
        public float switchOnDuration = 0.4f;
        public float respawnFlashDuration = 0.35f;
    }
}
