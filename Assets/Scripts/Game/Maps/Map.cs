using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.Release;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.Localization;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map", menuName = "CQC/World/Map", order = -940)]
    public class Map : ScriptableObject
    {
        [SerializeField, Tooltip("Stable ID saved playlists use. Kept equal to this asset's GUID by the editor.")]
        private string contentId;
        [SerializeField, Tooltip("Map name. Edit the text in the Content string table.")]
        private LocalizedString displayNameText = new();
        [SerializeField, Tooltip("Hero image shown in the map selector. Variants can override it.")]
        private Sprite preview;
        [SerializeField, Tooltip("Short player-facing blurb shown in the map selector. Edit the text in the Content string table.")]
        private LocalizedString descriptionText = new();
        [SerializeField] private MapVariant[] variants = System.Array.Empty<MapVariant>();

        [Header("Release")]
        [SerializeField, Tooltip("Builds this map can be played in. Shown locked in the others, and Random never picks it there.")]
        private ReleaseFlags inRelease = ReleaseFlags.FullGame;
        [SerializeField, Tooltip("Test/debug map: left out entirely unless CQC_ENABLE_DEV_LEVELS is defined.")]
        private bool developmentOnly;

        [Header("Selector Info")]
        [SerializeField, Tooltip("Tints the menu background while this map is shown.")]
        private Color themeColor = Superficial35Palette.Cyan;
        [SerializeField, Tooltip("Optional looping clip played in the selector's preview panel instead of the image.")]
        private UnityEngine.Video.VideoClip previewVideo;
        [SerializeField] private MapSize size = MapSize.Medium;
        [SerializeField, Range(1, 4)] private int minPlayers = 2;
        [SerializeField, Range(1, 4)] private int maxPlayers = 4;
        [SerializeField, Tooltip("Short feature tags shown as chips, e.g. \"Hazards\". Edit the text in the Content string table.")]
        private LocalizedString[] tagsText = System.Array.Empty<LocalizedString>();


        /// <summary>Stable ID saved playlists use; survives renames and moves.</summary>
        public string ContentId => contentId;
        public string DisplayName => displayNameText.Resolve();
        public Sprite Preview => preview;
        public string Description => descriptionText.Resolve();
        public IReadOnlyList<MapVariant> Variants => variants;
        public Color ThemeColor => themeColor;
        public UnityEngine.Video.VideoClip PreviewVideo => previewVideo;
        public MapSize Size => size;
        public int MinPlayers => minPlayers;
        public int MaxPlayers => maxPlayers;
        public int TagCount => tagsText.Length;
        public string GetTag(int index) => tagsText[index].Resolve();
        public ReleaseFlags InRelease => inRelease;
        public bool IsAvailableInCurrentRelease => CurrentRelease.Allows(inRelease);
        public bool DevelopmentOnly => developmentOnly;

        /// <summary>False for development-only maps in builds without CQC_ENABLE_DEV_LEVELS; such maps are not offered at all.</summary>
        public bool IsPresent
        {
            get
            {
#if CQC_ENABLE_DEV_LEVELS
                return true;
#else
                return !developmentOnly;
#endif
            }
        }

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (minPlayers > maxPlayers)
                minPlayers = maxPlayers;
        }
#endif
    }
}
