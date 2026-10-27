using System;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.UI.DamageNumbers
{
    /// <summary>
    /// Every size, colour, timing and strength the damage numbers use. A number bursts out of the impact point with a
    /// white flash and a springy overshoot, hops up to its slot above the ship, holds and blinks out. Digits are the
    /// pixel font in chunky form (hard black outline, a dark drop under it) in one palette swatch per hit size, with Red
    /// kept for the kill, and the motion steps on a pixel grid. Every hit throws square sparks and a white cross flash; bigger hits add ring shockwaves and a light
    /// pulse, and the hit that kills slams in. Quick follow-up hits count up on the number already showing. Damage the shield
    /// soaked shows in its own colour and counts up separately from hull damage.
    /// </summary>
    [CreateAssetMenu(fileName = "DamageNumberJuice", menuName = "CQC/UI/Juice/Damage Numbers", order = -896)]
    public sealed class DamageNumberJuice : ScriptableObject
    {
        /// <summary>Colours for one band of hit size: the digits' face and the drop under them (palette swatches).</summary>
        [Serializable]
        public struct Tier
        {
            [Tooltip("Share of full health a hit must take to use this tier.")]
            [Range(0f, 1f)] public float from;
            public Color face;
            public Color extrude;

            public Tier(float from, Color face, Color extrude)
            {
                this.from = from;
                this.face = face;
                this.extrude = extrude;
            }
        }

        [Header("Look")]
        [Tooltip("Jersey 15: chunky, readable pixel-flavoured digits.")]
        public TMP_FontAsset font;
        [Tooltip("Hard outline thickness (TMP SDF units, 0 to 1).")]
        [Range(0f, 1f)] public float outlineWidth = 0.28f;
        public Color outlineColor = Superficial35Palette.Black;
        [Tooltip("How far the dark drop sits under the digits (TMP underlay units, negative is down).")]
        [Range(-2f, 0f)] public float extrudeOffset = -1.1f;
        [Tooltip("Thickens the drop so it reads as a solid 3D edge (TMP underlay dilate).")]
        [Range(0f, 1f)] public float extrudeDilate = 0.3f;
        [Tooltip("Edge crispness (TMP sharpness, -1 to 1). Higher keeps outline and drop edges hard, with less blending.")]
        [Range(-1f, 1f)] public float sharpness = 1f;
        public Color flashColor = Superficial35Palette.White;
        [Tooltip("Sorting order of the numbers; sparks and rings sit just under them.")]
        public int sortingOrder = 520;

        [Header("Colours by hit size (lowest first)")]
        [Tooltip("Red is kept for the kill, so leave it out of these.")]
        public Tier[] tiers =
        {
            new(0f, Superficial35Palette.Ice, Superficial35Palette.Ink),
            new(0.1f, Superficial35Palette.Yellow, Superficial35Palette.Ink),
            new(0.22f, Superficial35Palette.Gold, Superficial35Palette.Ink),
        };
        [Tooltip("Critical one-shot crashes and the hit that kills.")]
        public Tier lethal = new(1f, Superficial35Palette.Red, Superficial35Palette.Ink);
        [Tooltip("Damage the shield soaked instead of the hull. Always a Normal hit: no rings or light, the shield shows its own ripple.")]
        public Tier shield = new(0f, Superficial35Palette.Cyan, Superficial35Palette.Ink);
        [Tooltip("Lethal numbers strobe to the flash colour this many times a second.")]
        [Min(0f)] public float lethalStrobe = 8f;

        [Header("Size")]
        [Tooltip("Height in world units of the number for a tiny hit.")]
        [Min(0.05f)] public float minHeight = 0.55f;
        [Tooltip("Height in world units of the number for a hit at or above Full Size At.")]
        [Min(0.05f)] public float maxHeight = 1.2f;
        [Tooltip("Share of full health a hit must take to get the biggest number.")]
        [Range(0.05f, 1f)] public float fullSizeAt = 0.5f;
        [Tooltip("Lethal hits are this much bigger again.")]
        [Min(1f)] public float lethalScale = 1.3f;

        [Header("Pixel Steps")]
        [Tooltip("Numbers, sparks, the cross and rings snap to a grid this many world units apart. 0 for smooth.")]
        [Min(0f)] public float pixelSize = 0.0625f;
        [Tooltip("Number scale moves in steps this size, so the pop reads as frames. 0 for smooth.")]
        [Min(0f)] public float scaleStep = 0.125f;
        [Tooltip("Ring strokes thin in this many steps as they fade.")]
        [Min(1)] public int ringSteps = 3;

        [Header("Pop")]
        [Tooltip("Seconds the face shows the flash colour as it pops.")]
        [Min(0f)] public float flashTime = 0.07f;
        [Tooltip("Spring stiffness of the scale pop. Higher snaps faster.")]
        [Min(1f)] public float popStiffness = 450f;
        [Tooltip("Spring damping of the scale pop. Lower overshoots more.")]
        [Min(0f)] public float popDamping = 15f;
        [Tooltip("Outward kick the scale spring starts with for a tiny hit; bigger hits kick up to half as hard again.")]
        [Min(0f)] public float popKick = 36f;
        [Tooltip("The lethal number slams in from this scale (OutBack) instead of springing.")]
        [Min(1f)] public float climaxSlam = 1.6f;
        [Min(0.01f)] public float climaxSlamTime = 0.28f;
        [Tooltip("Seconds to hop from the impact point to the slot above the ship.")]
        [Min(0.01f)] public float hopTime = 0.3f;

        [Header("Placement")]
        [Tooltip("How far above the ship's centre the number settles, in world units.")]
        [Min(0f)] public float anchorHeight = 1.3f;
        [Tooltip("Older numbers on the same ship move up by this much when a new one arrives.")]
        [Min(0f)] public float stackSpacing = 0.8f;

        [Header("Hold & Exit")]
        [Tooltip("Hits taking at least this share of full health are Accent hits (rings and light).")]
        [Range(0f, 1f)] public float accentFrom = 0.22f;
        [Min(0f)] public float normalHold = 0.7f;
        [Min(0f)] public float accentHold = 1f;
        [Min(0f)] public float climaxHold = 1.5f;
        [Tooltip("Seconds spent blinking out at the end.")]
        [Min(0.01f)] public float exitTime = 0.3f;
        [Tooltip("Blinks per second while leaving.")]
        [Min(1f)] public float blinkRate = 20f;

        [Header("Combo")]
        [Tooltip("A hit within this many seconds of the last adds to the number already showing.")]
        [Min(0f)] public float comboWindow = 0.7f;
        [Tooltip("Seconds the number takes to count up to the new total.")]
        [Min(0.01f)] public float countUpTime = 0.2f;
        [Tooltip("Extra scale kick each follow-up hit gives the number.")]
        [Min(0f)] public float comboKick = 24f;

        [Header("Sparks")]
        [Min(0)] public int minSparks = 5;
        [Min(0)] public int maxSparks = 14;
        [Min(0f)] public float sparkSpeed = 9f;
        [Tooltip("Square spark size in world units; they shrink in steps as they die.")]
        [Min(0.001f)] public float sparkSize = 0.12f;
        [Min(0.01f)] public float sparkLifetime = 0.3f;
        [Tooltip("How far sparks fan out either side of the bounce direction, in degrees (180 = all round).")]
        [Range(0f, 180f)] public float sparkFan = 70f;

        [Header("Cross Flash")]
        [Tooltip("Seconds the white cross shows at the impact.")]
        [Min(0f)] public float crossFlashTime = 0.07f;
        [Tooltip("Arm-to-arm size of the cross for a tiny hit, in world units; grows with the hit.")]
        [Min(0f)] public float crossSize = 0.9f;
        [Min(0.001f)] public float crossStroke = 0.1f;

        [Header("Shockwave (Accent and lethal hits)")]
        [Tooltip("Ring radius in world units as it starts, at the impact point.")]
        [Min(0f)] public float ringRadius = 0.7f;
        [Tooltip("How far the ring reaches, as a multiple of its starting radius.")]
        [Min(1f)] public float ringScale = 2.2f;
        [Min(0.01f)] public float ringTime = 0.45f;
        [Tooltip("Ring stroke as a fraction of its starting radius.")]
        [Range(0.01f, 0.3f)] public float ringStroke = 0.08f;
        [Range(0f, 1f)] public float ringAlpha = 0.85f;
        [Tooltip("Seconds between the lethal hit's two shockwaves.")]
        [Min(0f)] public float climaxRingStagger = 0.1f;
        [Tooltip("Dashes on the lethal hit's second, dashed shockwave.")]
        [Min(1)] public int ringDashes = 16;

        [Header("Light")]
        [Tooltip("EXPERIMENT: a brief light in the hit's colour pulses at Accent and lethal impacts. Untick to revert.")]
        public bool impactLight = true;
        [Min(0f)] public float lightIntensity = 2.5f;
        [Min(0f)] public float lightRadius = 3.5f;
        [Min(0.01f)] public float lightTime = 0.5f;
    }
}
