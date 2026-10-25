using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Every tunable of a ship's respawn: the warning at the arrival point, the warp-in and the spawn protection blink.</summary>
    [CreateAssetMenu(fileName = "ShipRespawnJuice", menuName = "CQC/Ship/Juice/Ship Respawn")]
    public sealed class ShipRespawnJuice : ScriptableObject
    {
        [Header("Telegraph (before the ship appears)")]
        [Tooltip("Rings and light. Sparks take the ship's own colours, falling back to this.")]
        public Superficial35Swatch telegraphColour = Superficial35Swatch.Cyan;
        [Min(1f), Tooltip("HDR boost so rings and sparks bloom.")] public float glow = 1.5f;
        [Min(0)] public int telegraphRings = 2;
        [Min(0f), Tooltip("Radius the rings start at before closing on the point, metres.")] public float telegraphRadius = 2.5f;
        [Min(0f), Tooltip("Ring stroke, metres.")] public float telegraphStroke = 0.08f;
        [Range(0f, 1f), Tooltip("Share of the lead each ring waits after the one before.")] public float telegraphStagger = 0.2f;
        [Min(0)] public int implosionSparks = 24;
        public Vector2 sparkSize = new(0.04f, 0.09f);
        [Min(1f), Tooltip("A glowing copy of the hull starts this many times bigger and shrinks onto the point.")]
        public float ghostScale = 2f;
        [Range(0f, 1f), Tooltip("Ghost hull opacity when it lands.")] public float ghostAlpha = 0.5f;
        [Min(0f)] public float telegraphLightIntensity = 1f;
        [Min(0f)] public float telegraphLightRadius = 4f;

        [Header("Warp-in (as the ship appears)")]
        public Superficial35Swatch warpColour = Superficial35Swatch.Mint;
        [Min(0.01f), Tooltip("Seconds the hull takes to cool from the warp colour to its own.")] public float warpTime = 0.35f;
        [Min(0f)] public float warpRingRadius = 2f;
        [Min(0.01f)] public float warpRingTime = 0.45f;
        [Min(0f)] public float warpLightIntensity = 1.5f;
        [Min(0f)] public float warpLightRadius = 4f;
        [Min(0.01f)] public float warpLightTime = 0.5f;
        [Min(0f)] public float warpImpulse = 0.1f;
        public AudioClip warpClip;

        [Header("Spawn protection")]
        [Min(1f), Tooltip("Hull blinks per second while the ship can't be hurt.")] public float blinkRate = 10f;
        [Range(0f, 1f), Tooltip("Hull opacity on the dim half of each blink.")] public float blinkAlpha = 0.25f;
    }
}
