using System;
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Background
{
    /// <summary>
    /// Pushes a <see cref="SpaceBackgroundTheme"/> into the pixel space background material on this
    /// renderer. Each map scene assigns its own theme on its Background instance. Applied once on
    /// enable (and on edit in the Editor). The only per-frame work is the arena edge's ship positions,
    /// pushed by whoever owns the arena bounds. The arena edge itself is drawn by a separate overlay renderer
    /// (sorted above ships and props) that gets the same property block.
    /// </summary>
    [ExecuteAlways, RequireComponent(typeof(Renderer))]
    public class SpaceBackground : MonoBehaviour
    {
        [NoAutoStaticsCleanup] private static readonly int s_PixelSize = Shader.PropertyToID("_PixelSize");
        [NoAutoStaticsCleanup] private static readonly int s_Seed = Shader.PropertyToID("_Seed");
        [NoAutoStaticsCleanup] private static readonly int s_Dimming = Shader.PropertyToID("_Dimming");
        [NoAutoStaticsCleanup] private static readonly int s_FeatureScale = Shader.PropertyToID("_FeatureScale");
        [NoAutoStaticsCleanup] private static readonly int s_Space0 = Shader.PropertyToID("_Space0");
        [NoAutoStaticsCleanup] private static readonly int s_Space1 = Shader.PropertyToID("_Space1");
        [NoAutoStaticsCleanup] private static readonly int s_SpaceHaze = Shader.PropertyToID("_SpaceHaze");
        [NoAutoStaticsCleanup] private static readonly int s_Neb0 = Shader.PropertyToID("_Neb0");
        [NoAutoStaticsCleanup] private static readonly int s_Neb1 = Shader.PropertyToID("_Neb1");
        [NoAutoStaticsCleanup] private static readonly int s_Neb2 = Shader.PropertyToID("_Neb2");
        [NoAutoStaticsCleanup] private static readonly int s_Neb3 = Shader.PropertyToID("_Neb3");
        [NoAutoStaticsCleanup] private static readonly int s_NebAccent0 = Shader.PropertyToID("_NebAccent0");
        [NoAutoStaticsCleanup] private static readonly int s_NebAccent1 = Shader.PropertyToID("_NebAccent1");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaScale = Shader.PropertyToID("_NebulaScale");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaCoverage = Shader.PropertyToID("_NebulaCoverage");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaWarp = Shader.PropertyToID("_NebulaWarp");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaRim = Shader.PropertyToID("_NebulaRim");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaDither = Shader.PropertyToID("_NebulaDither");
        [NoAutoStaticsCleanup] private static readonly int s_AccentAmount = Shader.PropertyToID("_AccentAmount");
        [NoAutoStaticsCleanup] private static readonly int s_DriftSpeed = Shader.PropertyToID("_DriftSpeed");
        [NoAutoStaticsCleanup] private static readonly int s_DriftFps = Shader.PropertyToID("_DriftFps");
        [NoAutoStaticsCleanup] private static readonly int s_NebulaParallax = Shader.PropertyToID("_NebulaParallax");
        [NoAutoStaticsCleanup] private static readonly int s_LaneEnabled = Shader.PropertyToID("_LaneEnabled");
        [NoAutoStaticsCleanup] private static readonly int s_Lane0 = Shader.PropertyToID("_Lane0");
        [NoAutoStaticsCleanup] private static readonly int s_Lane1 = Shader.PropertyToID("_Lane1");
        [NoAutoStaticsCleanup] private static readonly int s_LaneDust = Shader.PropertyToID("_LaneDust");
        [NoAutoStaticsCleanup] private static readonly int s_LaneAngle = Shader.PropertyToID("_LaneAngle");
        [NoAutoStaticsCleanup] private static readonly int s_LaneOffset = Shader.PropertyToID("_LaneOffset");
        [NoAutoStaticsCleanup] private static readonly int s_LaneWidth = Shader.PropertyToID("_LaneWidth");
        [NoAutoStaticsCleanup] private static readonly int s_LaneDustAmount = Shader.PropertyToID("_LaneDustAmount");
        [NoAutoStaticsCleanup] private static readonly int s_LaneStars = Shader.PropertyToID("_LaneStars");
        [NoAutoStaticsCleanup] private static readonly int s_LaneParallax = Shader.PropertyToID("_LaneParallax");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyEnabled = Shader.PropertyToID("_GalaxyEnabled");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyArm = Shader.PropertyToID("_GalaxyArm");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyMid = Shader.PropertyToID("_GalaxyMid");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyCore = Shader.PropertyToID("_GalaxyCore");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyPos = Shader.PropertyToID("_GalaxyPos");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxySize = Shader.PropertyToID("_GalaxySize");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyTilt = Shader.PropertyToID("_GalaxyTilt");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyAngle = Shader.PropertyToID("_GalaxyAngle");
        [NoAutoStaticsCleanup] private static readonly int s_GalaxyWind = Shader.PropertyToID("_GalaxyWind");
        [NoAutoStaticsCleanup] private static readonly int s_StarFar = Shader.PropertyToID("_StarFar");
        [NoAutoStaticsCleanup] private static readonly int s_StarMid = Shader.PropertyToID("_StarMid");
        [NoAutoStaticsCleanup] private static readonly int s_StarTintA = Shader.PropertyToID("_StarTintA");
        [NoAutoStaticsCleanup] private static readonly int s_StarTintB = Shader.PropertyToID("_StarTintB");
        [NoAutoStaticsCleanup] private static readonly int s_StarHero = Shader.PropertyToID("_StarHero");
        [NoAutoStaticsCleanup] private static readonly int s_StarDensityFar = Shader.PropertyToID("_StarDensityFar");
        [NoAutoStaticsCleanup] private static readonly int s_StarDensityMid = Shader.PropertyToID("_StarDensityMid");
        [NoAutoStaticsCleanup] private static readonly int s_StarDensityHero = Shader.PropertyToID("_StarDensityHero");
        [NoAutoStaticsCleanup] private static readonly int s_TwinkleFps = Shader.PropertyToID("_TwinkleFps");
        [NoAutoStaticsCleanup] private static readonly int s_TwinkleAmount = Shader.PropertyToID("_TwinkleAmount");
        [NoAutoStaticsCleanup] private static readonly int s_HeroBloom = Shader.PropertyToID("_HeroBloom");
        [NoAutoStaticsCleanup] private static readonly int s_StarParallax = Shader.PropertyToID("_StarParallax");
        [NoAutoStaticsCleanup] private static readonly int s_Dust0 = Shader.PropertyToID("_Dust0");
        [NoAutoStaticsCleanup] private static readonly int s_DustEdge0 = Shader.PropertyToID("_DustEdge0");
        [NoAutoStaticsCleanup] private static readonly int s_Dust1 = Shader.PropertyToID("_Dust1");
        [NoAutoStaticsCleanup] private static readonly int s_DustEdge1 = Shader.PropertyToID("_DustEdge1");
        [NoAutoStaticsCleanup] private static readonly int s_Dust2 = Shader.PropertyToID("_Dust2");
        [NoAutoStaticsCleanup] private static readonly int s_DustEdge2 = Shader.PropertyToID("_DustEdge2");
        [NoAutoStaticsCleanup] private static readonly int s_DustAmount = Shader.PropertyToID("_DustAmount");
        [NoAutoStaticsCleanup] private static readonly int s_DustScale = Shader.PropertyToID("_DustScale");
        [NoAutoStaticsCleanup] private static readonly int s_DustParallax = Shader.PropertyToID("_DustParallax");
        [NoAutoStaticsCleanup] private static readonly int s_RockEnabled = Shader.PropertyToID("_RockEnabled");
        [NoAutoStaticsCleanup] private static readonly int s_RockShadow = Shader.PropertyToID("_RockShadow");
        [NoAutoStaticsCleanup] private static readonly int s_RockBase = Shader.PropertyToID("_RockBase");
        [NoAutoStaticsCleanup] private static readonly int s_RockLight = Shader.PropertyToID("_RockLight");
        [NoAutoStaticsCleanup] private static readonly int s_RockDensity = Shader.PropertyToID("_RockDensity");
        [NoAutoStaticsCleanup] private static readonly int s_RockSize = Shader.PropertyToID("_RockSize");
        [NoAutoStaticsCleanup] private static readonly int s_RockSpinFps = Shader.PropertyToID("_RockSpinFps");
        [NoAutoStaticsCleanup] private static readonly int s_RockParallax = Shader.PropertyToID("_RockParallax");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaCenter = Shader.PropertyToID("_ArenaCenter");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaRadius = Shader.PropertyToID("_ArenaRadius");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaEdge = Shader.PropertyToID("_ArenaEdge");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaEdgeNear = Shader.PropertyToID("_ArenaEdgeNear");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaOutsideTint = Shader.PropertyToID("_ArenaOutsideTint");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaShape = Shader.PropertyToID("_ArenaShape");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaOutside = Shader.PropertyToID("_ArenaOutside");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaShips = Shader.PropertyToID("_ArenaShips");
        [NoAutoStaticsCleanup] private static readonly int s_ArenaShipCount = Shader.PropertyToID("_ArenaShipCount");

        /// <summary>Most ships the arena edge can brighten for at once; extra ships are ignored.</summary>
        public const int MaxArenaShips = 8;

        [SerializeField, Tooltip("This map's sky. Leave empty to use the material's own values.")]
        private SpaceBackgroundTheme theme;
        [SerializeField, Tooltip("Draws the arena edge over gameplay: the background plane's mesh with the ArenaEdgeOverlay material, sorted above ships and props.")]
        private Renderer arenaEdge;

        private Renderer m_Renderer;
        private MaterialPropertyBlock m_Block;
        private SpaceBackgroundTheme m_Subscribed;

        private bool m_HasArena;
        private Vector2 m_ArenaCenter;
        private float m_ArenaRadius;
        private ArenaEdgeLook m_ArenaLook;
        private readonly Vector4[] m_ArenaShips = new Vector4[MaxArenaShips];
        private int m_ArenaShipCount;

        public SpaceBackgroundTheme Theme {
            get => theme;
            set {
                theme = value;
                Apply();
            }
        }

        private void OnEnable()
        {
            Apply();
        }

        private void OnDisable()
        {
            Subscribe(null);
        }

        /// <summary>
        /// Presentation-only: darkens the sky by <paramref name="extra"/> on top of the theme's own dimming (negative
        /// values brighten towards it, never past full brightness). 0 restores the theme. Used by the match intro.
        /// </summary>
        public void SetPresentationDimming(float extra)
        {
            if (m_Renderer == null) m_Renderer = GetComponent<Renderer>();
            if (m_Renderer == null) return;

            float baseDimming = theme != null
                ? theme.dimming
                : m_Renderer.sharedMaterial != null ? m_Renderer.sharedMaterial.GetFloat(s_Dimming) : 0f;
            m_Block ??= new MaterialPropertyBlock();
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetFloat(s_Dimming, Mathf.Clamp01(baseDimming + extra));
            PushBlock(m_Block);
        }

        /// <summary>Writes the theme into this renderer's property block.</summary>
        public void Apply()
        {
            Subscribe(theme);
            if (m_Renderer == null) m_Renderer = GetComponent<Renderer>();
            if (m_Renderer == null) return;
            m_Block ??= new MaterialPropertyBlock();
            m_Block.Clear();
            if (theme == null) {
                WriteArena();
                PushBlock(m_HasArena ? m_Block : null);
                return;
            }

            var t = theme;
            m_Block.SetFloat(s_PixelSize, t.pixelSize);
            m_Block.SetFloat(s_Seed, t.seed);
            m_Block.SetFloat(s_FeatureScale, t.featureScale);
            m_Block.SetFloat(s_Dimming, t.dimming);

            SetSwatch(s_Space0, t.space.deep);
            SetSwatch(s_Space1, t.space.haze);
            m_Block.SetFloat(s_SpaceHaze, t.space.hazeAmount);

            var n = t.nebula;
            SetSwatch(s_Neb0, n.ramp0);
            SetSwatch(s_Neb1, n.ramp1);
            SetSwatch(s_Neb2, n.ramp2);
            SetSwatch(s_Neb3, n.ramp3);
            SetSwatch(s_NebAccent0, n.accent0);
            SetSwatch(s_NebAccent1, n.accent1);
            m_Block.SetFloat(s_NebulaScale, n.scale);
            m_Block.SetFloat(s_NebulaCoverage, n.coverage);
            m_Block.SetFloat(s_NebulaWarp, n.warp);
            m_Block.SetFloat(s_NebulaRim, n.rimLight);
            m_Block.SetFloat(s_NebulaDither, n.dither);
            m_Block.SetFloat(s_AccentAmount, n.accentAmount);
            m_Block.SetFloat(s_DriftSpeed, n.driftSpeed);
            m_Block.SetFloat(s_DriftFps, n.driftFps);
            m_Block.SetFloat(s_NebulaParallax, n.parallax);

            var b = t.band;
            m_Block.SetFloat(s_LaneEnabled, b.enabled ? 1f : 0f);
            SetSwatch(s_Lane0, b.glow);
            SetSwatch(s_Lane1, b.core);
            SetSwatch(s_LaneDust, b.dust);
            m_Block.SetFloat(s_LaneAngle, b.angle);
            m_Block.SetFloat(s_LaneOffset, b.offset);
            m_Block.SetFloat(s_LaneWidth, b.width);
            m_Block.SetFloat(s_LaneDustAmount, b.dustAmount);
            m_Block.SetFloat(s_LaneStars, b.starDensity);
            m_Block.SetFloat(s_LaneParallax, b.parallax);

            var g = t.galaxy;
            m_Block.SetFloat(s_GalaxyEnabled, g.enabled ? 1f : 0f);
            SetSwatch(s_GalaxyArm, g.arms);
            SetSwatch(s_GalaxyMid, g.inner);
            SetSwatch(s_GalaxyCore, g.core);
            m_Block.SetVector(s_GalaxyPos, g.position);
            m_Block.SetFloat(s_GalaxySize, g.radius);
            m_Block.SetFloat(s_GalaxyTilt, g.tilt);
            m_Block.SetFloat(s_GalaxyAngle, g.angle);
            m_Block.SetFloat(s_GalaxyWind, g.armWind);

            var s = t.stars;
            SetSwatch(s_StarFar, s.far);
            SetSwatch(s_StarMid, s.mid);
            SetSwatch(s_StarTintA, s.tintA);
            SetSwatch(s_StarTintB, s.tintB);
            SetSwatch(s_StarHero, s.hero);
            m_Block.SetFloat(s_StarDensityFar, s.farDensity);
            m_Block.SetFloat(s_StarDensityMid, s.midDensity);
            m_Block.SetFloat(s_StarDensityHero, s.heroDensity);
            m_Block.SetFloat(s_TwinkleFps, s.twinkleFps);
            m_Block.SetFloat(s_TwinkleAmount, s.twinkleAmount);
            m_Block.SetFloat(s_HeroBloom, s.heroBloom);
            m_Block.SetVector(s_StarParallax, s.parallax);

            var m = t.midLayer;
            SetSwatch(s_Dust0, m.far.color);
            SetSwatch(s_DustEdge0, m.far.litEdge);
            SetSwatch(s_Dust1, m.mid.color);
            SetSwatch(s_DustEdge1, m.mid.litEdge);
            SetSwatch(s_Dust2, m.near.color);
            SetSwatch(s_DustEdge2, m.near.litEdge);
            m_Block.SetVector(s_DustAmount, new Vector4(m.far.amount, m.mid.amount, m.near.amount, 0f));
            m_Block.SetVector(s_DustScale, new Vector4(m.far.scale, m.mid.scale, m.near.scale, 0f));
            m_Block.SetVector(s_DustParallax, new Vector4(m.far.parallax, m.mid.parallax, m.near.parallax, 0f));
            m_Block.SetFloat(s_RockEnabled, m.asteroidsEnabled ? 1f : 0f);
            SetSwatch(s_RockShadow, m.asteroidShadow);
            SetSwatch(s_RockBase, m.asteroidBase);
            SetSwatch(s_RockLight, m.asteroidLit);
            m_Block.SetFloat(s_RockDensity, m.asteroidDensity);
            m_Block.SetVector(s_RockSize, m.asteroidRadius);
            m_Block.SetFloat(s_RockSpinFps, m.asteroidSpinFps);
            m_Block.SetFloat(s_RockParallax, m.asteroidParallax);

            WriteArena();
            PushBlock(m_Block);
        }

        /// <summary>
        /// Draws the arena's edge over gameplay: a dashed ring of <paramref name="radius"/> around
        /// <paramref name="center"/>, with everything outside dithered darker. A radius of 0 or less removes it.
        /// </summary>
        public void SetArena(Vector2 center, float radius, in ArenaEdgeLook look)
        {
            m_HasArena = radius > 0f;
            m_ArenaCenter = center;
            m_ArenaRadius = radius;
            m_ArenaLook = look;
            Apply();
        }

        /// <summary>
        /// Presentation-only: where the ships are, so the arena edge brightens near them. Call once a frame; at most
        /// <see cref="MaxArenaShips"/> are used.
        /// </summary>
        public void SetArenaShips(ReadOnlySpan<Vector2> positions)
        {
            if (!m_HasArena || m_Block == null || m_Renderer == null)
                return;

            m_ArenaShipCount = Mathf.Min(positions.Length, MaxArenaShips);
            for (int i = 0; i < m_ArenaShipCount; i++)
                m_ArenaShips[i] = new Vector4(positions[i].x, positions[i].y, 0f, 0f);
            m_Renderer.GetPropertyBlock(m_Block);
            m_Block.SetVectorArray(s_ArenaShips, m_ArenaShips);
            m_Block.SetFloat(s_ArenaShipCount, m_ArenaShipCount);
            PushBlock(m_Block);
        }

        private void WriteArena()
        {
            m_Block.SetFloat(s_ArenaRadius, m_HasArena ? m_ArenaRadius : 0f);
            if (!m_HasArena)
                return;

            var look = m_ArenaLook;
            m_Block.SetVector(s_ArenaCenter, m_ArenaCenter);
            SetSwatch(s_ArenaEdge, look.edge);
            SetSwatch(s_ArenaEdgeNear, look.edgeNearShip);
            SetSwatch(s_ArenaOutsideTint, look.outsideTint);
            m_Block.SetVector(s_ArenaShape,
                new Vector4(look.edgeWidthPixels, look.stripePixels, look.edgeBaseAlpha, look.proximityRange));
            m_Block.SetVector(s_ArenaOutside,
                new Vector4(look.outsideDim, look.outsideFade, Mathf.Max(1f, look.nearShipGlow), look.pulse));
            m_Block.SetVectorArray(s_ArenaShips, m_ArenaShips);
            m_Block.SetFloat(s_ArenaShipCount, m_ArenaShipCount);
        }

        // The overlay shares the sky's block so its art-pixel grid, dimming and arena values always match.
        private void PushBlock(MaterialPropertyBlock block)
        {
            m_Renderer.SetPropertyBlock(block);
            if (arenaEdge != null) arenaEdge.SetPropertyBlock(block);
        }

        private void SetSwatch(int id, Superficial35Swatch swatch)
        {
            m_Block.SetColor(id, Superficial35PaletteUtility.Get(swatch));
        }

        private void Subscribe(SpaceBackgroundTheme target)
        {
            if (m_Subscribed == target) return;
            if (m_Subscribed != null) m_Subscribed.Changed -= Apply;
            m_Subscribed = target;
            if (m_Subscribed != null) m_Subscribed.Changed += Apply;
        }
    }
}
