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

        public string DisplayName => displayName;
        public Sprite Preview => preview;
        public string Description => description;
        public IReadOnlyList<MapVariant> Variants => variants;
    }
}
