using Eflatun.SceneReference;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map Variant", menuName = "CQC/Maps/Map Variant", order = 100)]
    public class MapVariant : ScriptableObject, IMapVariant
    {
        [field: SerializeField] public SceneReference Scene { get; private set; }
    }
}