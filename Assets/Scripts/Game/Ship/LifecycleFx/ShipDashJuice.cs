using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>Every tunable of the dash burst: hull afterimages.</summary>
    [CreateAssetMenu(fileName = "ShipDashJuice", menuName = "CQC/Ship/Juice/Ship Dash")]
    public sealed class ShipDashJuice : ScriptableObject
    {
        [Header("Afterimages")]
        [Tooltip("Ghost copies of the hull dropped along the dash.")]
        [Range(0, 12)] public int ghostCount = 3;
        [Min(0.005f), Tooltip("Seconds between ghosts.")] public float ghostInterval = 0.035f;
        [Min(0.01f), Tooltip("Seconds a ghost takes to fade.")] public float ghostLife = 0.2f;
        [Range(0f, 1f), Tooltip("Opacity of the first ghost; later ones start fainter.")] public float ghostAlpha = 0.4f;
        [Range(0.5f, 1.5f), Tooltip("Scale a ghost shrinks to as it fades.")] public float ghostEndScale = 0.85f;
        [Tooltip("Ghost tint.")] public Superficial35Swatch ghostColour = Superficial35Swatch.Cyan;
        [Tooltip("Sorting order relative to the hull (negative = behind it).")] public int ghostSortingOffset = -1;
    }
}
