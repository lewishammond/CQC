using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map Variant", menuName = "CQC/Maps/Map Variant", order = 100)]
    public class MapVariant : ScriptableObject, IMapVariant
    {
        [SerializeField] private Map map;
        [field: SerializeField] public SceneReference Scene { get; private set; }

        public string DisplayName => map != null && !string.IsNullOrWhiteSpace(map.DisplayName)
            ? map.DisplayName
            : name;
    }
}
