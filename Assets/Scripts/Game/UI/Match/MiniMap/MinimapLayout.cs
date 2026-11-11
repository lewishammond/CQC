using CQC.Game.Splitscreen;
using UnityEngine;

namespace CQC.Game.UI.Match.Minimap
{
    /// <summary>Where the minimap sits on screen for a player count.</summary>
    public enum MinimapPlacement
    {
        Hidden,
        /// <summary>1 player: a small map in the bottom-right corner.</summary>
        Corner,
        /// <summary>2 and 4 players (and 3 with the setting on): a small map where the views meet.</summary>
        Centre,
        /// <summary>3 players: filling the unused view.</summary>
        EmptySlot,
    }

    /// <summary>Pure placement rules, kept apart from the view so they can be tested.</summary>
    public static class MinimapLayout
    {
        public static MinimapPlacement PlacementFor(int playerCount, bool centreThreePlayers)
        {
            if (playerCount <= 0)
                return MinimapPlacement.Hidden;
            if (playerCount == 1)
                return MinimapPlacement.Corner;
            if (!centreThreePlayers && SplitscreenController.TryGetEmptySlotViewport(playerCount, out _))
                return MinimapPlacement.EmptySlot;
            return MinimapPlacement.Centre;
        }

        /// <summary>Maps a world point to a -1..1 position inside the arena disc (clamped to the rim).</summary>
        public static Vector2 WorldToMap(Vector2 world, Vector2 arenaCentre, float arenaRadius)
        {
            if (arenaRadius <= 0f)
                return Vector2.zero;
            Vector2 local = (world - arenaCentre) / arenaRadius;
            return local.sqrMagnitude > 1f ? local.normalized : local;
        }
    }
}
