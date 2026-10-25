using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Every tunable of a ship's death: the hull going critical, the chain of blasts and the final burst.</summary>
    [CreateAssetMenu(fileName = "ShipDeathJuice", menuName = "CQC/Ship/Juice/Ship Death")]
    public sealed class ShipDeathJuice : ScriptableObject
    {
        [Header("Critical hull (until the hull hides)")]
        [Tooltip("The hull flickers between these while it goes critical.")]
        public Superficial35Swatch[] criticalColours = { Superficial35Swatch.White, Superficial35Swatch.Orange, Superficial35Swatch.Red };
        [Min(1f), Tooltip("Colour changes per second.")] public float flickerRate = 24f;
        [Min(1f), Tooltip("How much the hull swells before it bursts.")] public float swellScale = 1.12f;
        [Min(0f), Tooltip("How far the hull shudders, metres.")] public float shudder = 0.05f;
        [Min(1), Tooltip("Shudders per second.")] public int shudderVibrato = 40;

        [Header("Chain explosions (before the burst)")]
        [Min(0)] public int chainCount = 3;
        [Min(0f), Tooltip("Blasts land this far from the ship's centre, metres.")] public float chainRadius = 0.6f;
        [Range(0f, 1f), Tooltip("Random shift of each blast's timing, as a share of the gap between blasts.")]
        public float chainJitter = 0.5f;

        [Header("Final burst (when the hull hides)")]
        [Min(0)] public int burstExplosions = 2;
        [Min(0f)] public float burstRadius = 1f;
        public Superficial35Swatch ringColour = Superficial35Swatch.Gold;
        public Superficial35Swatch secondRingColour = Superficial35Swatch.White;
        [Min(1f), Tooltip("HDR boost so rings and debris bloom.")] public float glow = 1.5f;
        [Min(0f)] public float ringRadius = 2.2f;
        [Min(0f), Tooltip("Stroke as a share of the ring's radius at the start.")] public float ringStroke = 0.12f;
        [Min(0.01f)] public float ringTime = 0.5f;
        [Min(0f)] public float secondRingDelay = 0.08f;
        [Min(0f)] public float lightIntensity = 2f;
        [Min(0f)] public float lightRadius = 3.5f;
        [Min(0.01f)] public float lightTime = 0.7f;

        [Header("Debris")]
        [Min(0)] public int debrisCount = 40;
        public Vector2 debrisSpeed = new(3f, 12f);
        public Vector2 debrisLifetime = new(0.4f, 1.3f);
        public Vector2 debrisSize = new(0.03f, 0.07f);
        [Range(0f, 1f), Tooltip("How much debris favours the direction the killing hit pushed.")]
        public float debrisPushBias = 0.35f;
        [Tooltip("Only used when the hull's own colours can't be read; debris normally takes the ship's colours.")]
        public Superficial35Swatch[] debrisColours =
            { Superficial35Swatch.White, Superficial35Swatch.Yellow, Superficial35Swatch.Gold, Superficial35Swatch.Orange, Superficial35Swatch.Red };

        [Header("Wreckage (hull chunks left where the ship died)")]
        [Min(0), Tooltip("The hull is cut into this many rows and columns of chunks. 0 = no chunks.")]
        public int shardGrid = 3;
        public Vector2 shardSpeed = new(3f, 8f);
        [Tooltip("Degrees per second.")] public Vector2 shardSpin = new(120f, 600f);
        [Min(0.1f)] public float shardLifetime = 2.2f;
        [Min(0f), Tooltip("How quickly chunks slow down.")] public float shardDrag = 1.4f;
        public Superficial35Swatch shardHotColour = Superficial35Swatch.Orange;
        public Superficial35Swatch shardCoolColour = Superficial35Swatch.Charcoal;
        [Min(1f), Tooltip("HDR boost on hot chunks.")] public float shardGlow = 2.5f;

        [Header("Aftermath (after the burst)")]
        [Min(0), Tooltip("Extra blasts that pop on the flying chunks.")] public int secondaryBlasts = 2;
        [Min(0f), Tooltip("Seconds after the burst the extra blasts are spread over.")] public float secondaryWindow = 0.9f;
        [Min(0)] public int emberCount = 20;
        public Vector2 emberSpeed = new(0.4f, 2.2f);
        public Vector2 emberLifetime = new(1.2f, 2.6f);
        public Vector2 emberSize = new(0.05f, 0.12f);
        [Tooltip("Only used when the hull's own colours can't be read; embers normally take the ship's colours.")]
        public Superficial35Swatch[] emberColours =
            { Superficial35Swatch.Orange, Superficial35Swatch.Red, Superficial35Swatch.Gray, Superficial35Swatch.Charcoal };

        [Header("Camera and sound")]
        [Min(0f), Tooltip("Shake on the cameras near the ship when it goes critical.")] public float criticalImpulse = 0.15f;
        [Min(0f), Tooltip("Shake on the cameras near the ship at the final burst.")] public float burstImpulse = 0.5f;
        public AudioClip criticalClip;
        public AudioClip burstClip;
    }
}
