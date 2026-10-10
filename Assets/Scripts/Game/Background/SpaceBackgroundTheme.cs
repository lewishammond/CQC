using System;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Background
{
    /// <summary>
    /// One map's sky for the pixel-art space background. Colours are palette swatches only,
    /// so a theme can never introduce an off-palette colour.
    /// </summary>
    [CreateAssetMenu(fileName = "SpaceTheme", menuName = "CQC/Background/Space Theme", order = 100)]
    public class SpaceBackgroundTheme : ScriptableObject
    {
        [Serializable]
        public struct SpaceSettings
        {
            public Superficial35Swatch deep;
            public Superficial35Swatch haze;
            [Range(0f, 1f), Tooltip("How much of the empty sky gets the dithered haze colour.")]
            public float hazeAmount;
        }

        [Serializable]
        public struct NebulaSettings
        {
            [Tooltip("Outer to inner cloud bands.")]
            public Superficial35Swatch ramp0, ramp1, ramp2, ramp3;
            [Tooltip("Swapped in for the inner bands where the accent noise is high.")]
            public Superficial35Swatch accent0, accent1;
            [Tooltip("Smaller = bigger clouds.")]
            public float scale;
            [Range(0f, 1f)] public float coverage;
            [Range(0f, 8f), Tooltip("How swirly the clouds are.")]
            public float warp;
            [Range(0f, 8f), Tooltip("Strength of the top-left light catching cloud edges.")]
            public float rimLight;
            [Range(0f, 1.5f), Tooltip("Width of the dithered fade between bands.")]
            public float dither;
            [Range(0f, 1f)] public float accentAmount;
            [Tooltip("How fast the clouds flow. 0 = still.")]
            public float driftSpeed;
            [Tooltip("Steps per second of the drift; low values keep the choppy pixel-art feel.")]
            public float driftFps;
            [Range(0f, 1f)] public float parallax;
        }

        [Serializable]
        public struct BandSettings
        {
            public bool enabled;
            public Superficial35Swatch glow, core, dust;
            public float angle;
            [Tooltip("In art pixels.")] public float offset;
            [Tooltip("In art pixels.")] public float width;
            [Range(0f, 1f)] public float dustAmount;
            [Range(0f, 1f), Tooltip("Dense single-pixel stars inside the band, in the Far Star colour. Off by default.")]
            public float starDensity;
            [Range(0f, 1f)] public float parallax;
        }

        [Serializable]
        public struct GalaxySettings
        {
            public bool enabled;
            public Superficial35Swatch arms, inner, core;
            [Tooltip("Offset from screen centre, in art pixels.")]
            public Vector2 position;
            [Tooltip("In art pixels.")] public float radius;
            [Range(0.15f, 1f)] public float tilt;
            public float angle;
            public float armWind;
        }

        [Serializable]
        public struct StarSettings
        {
            public Superficial35Swatch far, mid, tintA, tintB, hero;
            [Range(0f, 1f), Tooltip("Single-pixel far stars in the Far Star colour. Off by default.")]
            public float farDensity;
            [Range(0f, 1f)] public float midDensity, heroDensity;
            [Tooltip("Twinkle steps per second. Each twinkling star blinks for one step every 5-10 steps.")]
            public float twinkleFps;
            [Range(0f, 1f), Tooltip("Fraction of stars that twinkle at all.")]
            public float twinkleAmount;
            [Range(1f, 3f), Tooltip("Pushes hero star centres over the bloom threshold for a small glow.")]
            public float heroBloom;
            [Tooltip("Parallax of the far, mid and hero layers.")]
            public Vector3 parallax;
        }

        [Serializable]
        public struct DustLayer
        {
            public Superficial35Swatch color, litEdge;
            [Range(0f, 1f), Tooltip("0 turns the layer off.")]
            public float amount;
            [Tooltip("Smaller = bigger wisps.")]
            public float scale;
            [Range(0f, 1f)] public float parallax;
        }

        [Serializable]
        public struct MidLayerSettings
        {
            [Tooltip("Dust wisps between the far sky and gameplay, far to near. Far layers read best lit and tinted, near ones as dark silhouettes; stacked at different parallax they give the sky depth.")]
            public DustLayer far, mid, near;
            [Tooltip("Sparse small asteroids, the closest background layer. Off by default so they don't compete with foreground asteroids.")]
            public bool asteroidsEnabled;
            public Superficial35Swatch asteroidShadow, asteroidBase, asteroidLit;
            [Range(0f, 1f), Tooltip("Chance of an asteroid in each ~8 unit cell.")]
            public float asteroidDensity;
            [Tooltip("Radius range in sky pixels.")]
            public Vector2 asteroidRadius;
            [Tooltip("Spin steps per second. 0 = no spin.")]
            public float asteroidSpinFps;
            [Range(0f, 1f)] public float asteroidParallax;
        }

        [Tooltip("World units per sky pixel.")]
        public float pixelSize = 0.08f;
        public int seed = 1;
        [Range(0.5f, 8f), Tooltip("Zooms the clouds, galactic band and galaxy. Sky pixels, dither and stars keep their size, so large maps get big formations that stay crisp.")]
        public float featureScale = 2.5f;
        [Range(0f, 1f), Tooltip("Darkens the whole background evenly. 0 = full brightness, 1 = black.")]
        public float dimming;
        public SpaceSettings space = new() {
            deep = Superficial35Swatch.Black, haze = Superficial35Swatch.Ink, hazeAmount = 0.35f,
        };
        public NebulaSettings nebula = new() {
            ramp0 = Superficial35Swatch.Indigo, ramp1 = Superficial35Swatch.Purple,
            ramp2 = Superficial35Swatch.Violet, ramp3 = Superficial35Swatch.Magenta,
            accent0 = Superficial35Swatch.Ocean, accent1 = Superficial35Swatch.Cyan,
            scale = 0.012f, coverage = 0.58f, warp = 2.2f, rimLight = 3f, dither = 0.7f,
            accentAmount = 0.35f, driftSpeed = 0.003f, driftFps = 6f, parallax = 0.08f,
        };
        public BandSettings band = new() {
            enabled = true, glow = Superficial35Swatch.Ink, core = Superficial35Swatch.Indigo,
            dust = Superficial35Swatch.Black, angle = 28f, offset = 0f, width = 70f,
            dustAmount = 0.6f, starDensity = 0f, parallax = 0.03f,
        };
        public GalaxySettings galaxy = new() {
            enabled = true, arms = Superficial35Swatch.Purple, inner = Superficial35Swatch.Violet,
            core = Superficial35Swatch.Blush, position = new Vector2(-150f, 70f), radius = 26f,
            tilt = 0.45f, angle = -25f, armWind = 2.6f,
        };
        public MidLayerSettings midLayer = new() {
            far = new DustLayer { color = Superficial35Swatch.Indigo, litEdge = Superficial35Swatch.Purple, amount = 0.3f, scale = 0.009f, parallax = 0.38f },
            mid = new DustLayer { color = Superficial35Swatch.Plum, litEdge = Superficial35Swatch.Purple, amount = 0.28f, scale = 0.007f, parallax = 0.52f },
            near = new DustLayer { color = Superficial35Swatch.Black, litEdge = Superficial35Swatch.Plum, amount = 0.22f, scale = 0.005f, parallax = 0.7f },
            asteroidsEnabled = false, asteroidShadow = Superficial35Swatch.Black, asteroidBase = Superficial35Swatch.Plum,
            asteroidLit = Superficial35Swatch.Mauve, asteroidDensity = 0.14f, asteroidRadius = new Vector2(3f, 9f),
            asteroidSpinFps = 1f, asteroidParallax = 0.65f,
        };
        public StarSettings stars = new() {
            far = Superficial35Swatch.Gray, mid = Superficial35Swatch.Ice, tintA = Superficial35Swatch.Gold,
            tintB = Superficial35Swatch.Mint, hero = Superficial35Swatch.White,
            farDensity = 0f, midDensity = 0.35f, heroDensity = 0.25f, twinkleFps = 1.5f, twinkleAmount = 0.12f, heroBloom = 1.35f,
            parallax = new Vector3(0.12f, 0.2f, 0.32f),
        };

        /// <summary>Raised when the theme is edited so live backgrounds can re-apply it.</summary>
        public event Action Changed;

        private void OnValidate()
        {
            pixelSize = Mathf.Max(0.005f, pixelSize);
            Changed?.Invoke();
        }
    }
}
