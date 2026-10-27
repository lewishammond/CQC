using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Every tunable of a ship's shield bubble: the ripple where shots land and the flash when it comes back online.</summary>
    [CreateAssetMenu(fileName = "ShipShieldJuice", menuName = "CQC/Ship/Juice/Ship Shield")]
    public sealed class ShipShieldJuice : ScriptableObject
    {
        [Header("Bubble")]
        [Tooltip("Material using the CQC/Ship/Shield shader. Its look (rim width, arc width and spread) is tuned there.")]
        public Material material;
        [Min(0.1f), Tooltip("Bubble radius as a multiple of the hull sprite's half-size.")] public float radiusScale = 1.6f;
        [Tooltip("Rim colour.")] public Superficial35Swatch colour = Superficial35Swatch.Cyan;
        [Tooltip("Hot centre of each impact.")] public Superficial35Swatch impactColour = Superficial35Swatch.Mint;
        [Min(1f), Tooltip("HDR boost so the bubble blooms.")] public float glow = 2f;
        [Tooltip("Sorting order above the hull sprite.")] public int sortingOffset = 2;

        [Header("Shield hits")]
        [Min(0.01f), Tooltip("Seconds an impact's arc takes to fade.")] public float hitTime = 0.3f;
        [Range(0f, 2f), Tooltip("Brightness of a routine hit.")] public float hitStrength = 1f;
        [Range(0f, 2f), Tooltip("Brightness of the hit that breaks the shield.")] public float breakStrength = 1.6f;

        [Header("Back online")]
        [Min(0.01f), Tooltip("Seconds the whole rim takes to fade after flashing on.")] public float onlineFlashTime = 0.6f;
        [Range(0f, 1f), Tooltip("Brightness of the whole-rim flash.")] public float onlineFlash = 1f;
        [Min(0f), Tooltip("Ring pulse reach, as a multiple of the bubble radius.")] public float onlineRingScale = 2f;
        [Min(0.01f)] public float onlineRingTime = 0.45f;
        [Min(0f), Tooltip("Ring stroke as a share of the bubble radius.")] public float onlineRingStroke = 0.05f;
        [Min(0f)] public float onlineLightIntensity = 0.2f;
        [Min(0f)] public float onlineLightRadius = 3f;
        [Min(0.01f)] public float onlineLightTime = 0.4f;
        [Tooltip("Optional; played on the ship's AudioSource when the shield comes back online.")]
        public AudioClip onlineClip;
        [Range(0f, 1f)] public float onlineVolume = 1f;
    }
}
