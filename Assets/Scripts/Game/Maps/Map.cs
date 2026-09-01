using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Maps
{
    [CreateAssetMenu(fileName = "Map", menuName = "CQC/Maps/Map", order = 99)]
    public class Map : ScriptableObject
    {
        [SerializeField] private MapVariant[] variants = System.Array.Empty<MapVariant>();

        public IReadOnlyList<MapVariant> Variants => variants;
    }
}
