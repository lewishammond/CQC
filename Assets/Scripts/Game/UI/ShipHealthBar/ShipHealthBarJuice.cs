using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.UI.ShipHealthBar
{
    /// <summary>Tunables for the hull pip bar drawn above every ship. Pip colours come from the HUD juice.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Ship Health Bar Juice", fileName = "ShipHealthBarJuice")]
    public sealed class ShipHealthBarJuice : ScriptableObject
    {
        [Tooltip("Hull colours and critical pulse, shared with the HUD hull row.")]
        public CQC.Game.UI.Player.Hud.PlayerHudJuice hud;

        [Header("Layout (world units)")]
        [Tooltip("How far above the ship's centre the bar sits.")]
        [Min(0f)] public float offset = 1.6f;
        [Min(1)] public int pipCount = 10;
        public Vector2 pipSize = new(0.14f, 0.2f);
        [Min(0f)] public float gap = 0.04f;
        [Tooltip("Dark plate padding around the pips.")]
        [Min(0f)] public float platePadding = 0.05f;
        public Color plateColor = new(Superficial35Palette.Ink.r, Superficial35Palette.Ink.g, Superficial35Palette.Ink.b, 0.6f);
        [Range(0f, 1f)] public float partialAlpha = 0.35f;
        [Tooltip("Pushes lit pips into HDR so they bloom (stops).")]
        [Range(0f, 3f)] public float glowStops = 0.4f;
        public int sortingOrder = 500;

        [Header("Juice")]
        public Color flashColor = Superficial35Palette.White;
        [Min(0.01f)] public float flashTime = 0.2f;
        [Range(1f, 1.15f)] public float hitSettle = 1.1f;
        [Min(0.01f)] public float settleTime = 0.25f;
        [Min(0.01f)] public float entranceTime = 0.28f;
    }
}
