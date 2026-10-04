using System.Collections.Generic;
using CQC.Game.Release;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map", menuName = "CQC/Maps/Map", order = 99)]
    public class Map : ScriptableObject
    {
        [SerializeField, Tooltip("Stable ID saved playlists use. Kept equal to this asset's GUID by the editor.")]
        private string contentId;
        [SerializeField] private string displayName;
        [SerializeField, Tooltip("Hero image shown in the map selector. Variants can override it.")]
        private Sprite preview;
        [SerializeField, TextArea(2, 6), Tooltip("Short player-facing blurb shown in the map selector.")]
        private string description;
        [SerializeField] private MapVariant[] variants = System.Array.Empty<MapVariant>();

        [Header("Release")]
        [SerializeField, Tooltip("Builds this map can be played in. Shown locked in the others, and Random never picks it there.")]
        private ReleaseFlags inRelease = ReleaseFlags.FullGame;

        [Header("Selector Info")]
        [SerializeField, Tooltip("Tints the menu background while this map is shown.")]
        private Color themeColor = Superficial35Palette.Cyan;
        [SerializeField, Tooltip("Optional looping clip played in the selector's preview panel instead of the image.")]
        private UnityEngine.Video.VideoClip previewVideo;
        [SerializeField] private MapSize size = MapSize.Medium;
        [SerializeField, Range(1, 4)] private int minPlayers = 2;
        [SerializeField, Range(1, 4)] private int maxPlayers = 4;
        [SerializeField, Tooltip("Short feature tags shown as chips, e.g. \"Hazards\".")]
        private string[] tags = System.Array.Empty<string>();

        /// <summary>Stable ID saved playlists use; survives renames and moves.</summary>
        public string ContentId => contentId;
        public string DisplayName => displayName;
        public Sprite Preview => preview;
        public string Description => description;
        public IReadOnlyList<MapVariant> Variants => variants;
        public Color ThemeColor => themeColor;
        public UnityEngine.Video.VideoClip PreviewVideo => previewVideo;
        public MapSize Size => size;
        public int MinPlayers => minPlayers;
        public int MaxPlayers => maxPlayers;
        public IReadOnlyList<string> Tags => tags;
        public ReleaseFlags InRelease => inRelease;
        public bool IsAvailableInCurrentRelease => CurrentRelease.Allows(inRelease);

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (minPlayers > maxPlayers)
                minPlayers = maxPlayers;
        }
#endif
    }
}
