using System.Collections.Generic;
using CQC.Game.Maps;

namespace CQC.Game.GameModes
{
    /// <summary>A map a game mode allows, with the variants of it that mode allows, in inspector order.</summary>
    public sealed class MapChoice
    {
        public MapChoice(Map map)
        {
            Map = map;
        }

        public Map Map { get; }
        public List<MapVariant> Variants { get; } = new();
    }
}
