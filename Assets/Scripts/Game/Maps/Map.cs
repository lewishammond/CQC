using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map", menuName = "CQC/Maps/Map", order = 99)]
    public class Map : ScriptableObject
    {
        [SerializeField] private string displayName;
        [SerializeField, Tooltip("Hero image shown in the map selector. Variants can override it.")]
        private Sprite preview;
        [SerializeField, TextArea(2, 6), Tooltip("Short player-facing blurb shown in the map selector.")]
        private string description;
        [SerializeField] private MapVariant[] variants = System.Array.Empty<MapVariant>();

        [Header("Selector Info")]
        [SerializeField] private MapSize size = MapSize.Medium;
        [SerializeField, Range(1, 4)] private int minPlayers = 2;
        [SerializeField, Range(1, 4)] private int maxPlayers = 4;
        [SerializeField, Tooltip("Short feature tags shown as chips, e.g. \"Hazards\".")]
        private string[] tags = System.Array.Empty<string>();

        public string DisplayName => displayName;
        public Sprite Preview => preview;
        public string Description => description;
        public IReadOnlyList<MapVariant> Variants => variants;
        public MapSize Size => size;
        public int MinPlayers => minPlayers;
        public int MaxPlayers => maxPlayers;
        public IReadOnlyList<string> Tags => tags;

#if UNITY_EDITOR
        private void OnValidate()
        {
            if (minPlayers > maxPlayers)
                minPlayers = maxPlayers;
        }
#endif
    }
}
