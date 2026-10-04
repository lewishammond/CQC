using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map Variant", menuName = "CQC/Maps/Map Variant", order = 100)]
    public class MapVariant : ScriptableObject, IMapVariant
    {
        [SerializeField, Tooltip("Stable ID saved playlists use. Kept equal to this asset's GUID by the editor.")]
        private string contentId;
        [SerializeField] private Map map;
        [field: SerializeField] public SceneReference Scene { get; private set; }
        [SerializeField, Tooltip("Shown on the variant tabs, e.g. \"Night\". Falls back to the asset name.")]
        private string variantName;
        [SerializeField, Tooltip("Replaces the Map's preview for this variant. Optional.")]
        private Sprite previewOverride;

        public Map Map => map;

        /// <summary>Stable ID saved playlists use; survives renames and moves.</summary>
        public string ContentId => contentId;

        public string DisplayName => map != null && !string.IsNullOrWhiteSpace(map.DisplayName)
            ? map.DisplayName
            : name;

        public string VariantName => string.IsNullOrWhiteSpace(variantName) ? name : variantName;

        /// <summary>This variant's own preview, or null when it uses its map's.</summary>
        public Sprite PreviewOverride => previewOverride;

        public Sprite Preview => previewOverride != null ? previewOverride : map != null ? map.Preview : null;
    }
}
