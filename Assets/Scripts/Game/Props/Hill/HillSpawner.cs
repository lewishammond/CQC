using System.Collections.Generic;
using CQC.Game.Levels;
using CQC.Game.Maps;
using UnityEngine;

namespace CQC.Game.Props.Hill
{
    /// <summary>
    /// Turns a level's <see cref="LevelMarkerRole.ObjectiveZone"/> markers into King of the Hill zones: one
    /// <see cref="HillZone"/> per marker, numbered by the marker's index, with its radius as the zone radius. Game modes
    /// call this when the match is prepared.
    /// </summary>
    public static class HillSpawner
    {
        /// <summary>
        /// Spawns <paramref name="prefab"/> at every Objective Zone marker under <paramref name="level"/>, in index order.
        /// Skips markers whose index already has a hill (one placed by hand). Returns how many were spawned.
        /// </summary>
        public static int SpawnFromMarkers(LevelRoot level, HillZone prefab)
        {
            if (level == null || prefab == null)
                return 0;

            var markers = new List<LevelMarker>();
            level.GetMarkers(LevelMarkerRole.ObjectiveZone, markers);
            int spawned = 0;
            foreach (LevelMarker marker in markers) {
                if (HillZone.Find(marker.Index) != null) {
                    Debug.LogWarning($"{marker.name}: another hill already has number {marker.Index + 1}; skipped.", marker);
                    continue;
                }

                HillZone hill = Object.Instantiate(prefab, marker.Position, Quaternion.identity, marker.transform);
                hill.name = $"Hill {marker.Index + 1}";
                hill.Setup(marker.Index, marker.Radius);
                spawned++;
            }

            return spawned;
        }
    }
}
