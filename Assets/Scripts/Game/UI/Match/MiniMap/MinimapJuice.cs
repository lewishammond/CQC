using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.Match.Minimap
{
    /// <summary>Every size, colour and timing for the match minimap. Lives in Assets/Data/Minimap.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Minimap Juice", fileName = "MinimapJuice")]
    public sealed class MinimapJuice : ScriptableObject
    {
        [Header("Layout (1080p reference px)")]
        [Tooltip("Map diameter when centred (2/4 players, or 3 with the setting on).")]
        public float centreSize = 270f;
        [Tooltip("Map diameter in the 1-player corner.")]
        public float cornerSize = 280f;
        [Tooltip("Gap from the screen edges in the 1-player corner.")]
        public float cornerMargin = 32f;
        [Tooltip("Share of the empty view's short side the map fills (3 players).")]
        [Range(0.3f, 1f)] public float emptySlotFill = 0.8f;
        public int sortingOrder = 400;

        [Header("Motion")]
        [Tooltip("Fade in once the match starts (GO).")]
        public float fadeInSeconds = 0.28f;
        [Tooltip("Fade out when the match ends.")]
        public float fadeOutSeconds = 0.16f;

        [Header("Frame")]
        public Superficial35Swatch frameColour = Superficial35Swatch.Cyan;
        public Superficial35Swatch fillColour = Superficial35Swatch.Black;
        [Range(0f, 1f)] public float fillAlpha = 0.85f;
        [Tooltip("Rim stroke as a share of the map radius.")]
        [Range(0.005f, 0.1f)] public float rimWidth = 0.025f;

        [Header("Rocks")]
        [Tooltip("Lone rocks narrower than this (in ships) are left off the map. Rocks inside a region always count.")]
        public float rockMinShips = 2f;
        public Superficial35Swatch rockColour = Superficial35Swatch.Charcoal;
        [Tooltip("Smallest rock dot, in map px.")]
        public float rockMinSize = 3f;
        [Tooltip("Seconds between scans for new, moved or destroyed props.")]
        public float rescanSeconds = 2f;

        [Header("Rock regions")]
        [Tooltip("Rocks whose edges are within this many ships of each other join the same group.")]
        public float regionLinkGapShips = 2.5f;
        [Tooltip("A group with at least this many rocks is drawn as one region instead of single rocks.")]
        public int regionMinRocks = 6;
        [Tooltip("How far (in ships) the region's edge reaches past its rocks. Larger = rounder, fewer holes.")]
        public float regionPaddingShips = 2f;
        public Superficial35Swatch regionColour = Superficial35Swatch.Charcoal;
        [Range(0f, 1f)] public float regionAlpha = 0.55f;
        public Superficial35Swatch regionEdgeColour = Superficial35Swatch.Gray;
        [Tooltip("Width of the region's edge line, as a share of the field threshold band.")]
        [Range(0f, 0.5f)] public float regionEdgeWidth = 0.12f;
        [Tooltip("Resolution of the baked region picture.")]
        public int regionTextureSize = 192;

        [Header("Stations")]
        [Tooltip("Station pieces are drawn as their real rectangles, at any size.")]
        public Superficial35Swatch stationColour = Superficial35Swatch.Mist;
        [Tooltip("Smallest station piece side, in map px.")]
        public float stationMinSize = 3f;

        [Header("Blips")]
        [Tooltip("Dark outline around ships, flags and power-ups so they read on any background.")]
        public Superficial35Swatch blipOutlineColour = Superficial35Swatch.Black;
        public float blipOutlineDistance = 1.5f;

        [Header("Power-ups")]
        public float powerUpSize = 12f;
        [Tooltip("Opacity of a power-up buoy while it recharges.")]
        [Range(0f, 1f)] public float powerUpRechargingAlpha = 0.3f;
        [Tooltip("Colour when the buoy has no effect assigned.")]
        public Superficial35Swatch powerUpFallbackColour = Superficial35Swatch.Cyan;

        [Header("Ships")]
        public float shipSize = 16f;
        [Tooltip("Colour for ships that don't belong to a joined player.")]
        public Superficial35Swatch unknownShipColour = Superficial35Swatch.Ice;

        [Header("Objectives")]
        public float flagSize = 16f;
        public float flagBaseSize = 22f;
        [Range(0f, 1f)] public float flagBaseAlpha = 0.6f;
        [Tooltip("Flag pulse speed (Hz) while it is away from its base.")]
        public float flagAwayPulseHz = 2f;
        public Superficial35Swatch hillColour = Superficial35Swatch.Gold;
        [Range(0f, 1f)] public float hillAlpha = 0.45f;
    }
}
