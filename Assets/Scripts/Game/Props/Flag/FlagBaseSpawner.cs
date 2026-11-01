using System.Collections.Generic;
using CQC.Game.Levels;
using CQC.Game.Maps;
using CQC.Game.Teams;
using UnityEngine;

namespace CQC.Game.Props.CTF
{
    /// <summary>
    /// Turns a level's <see cref="LevelMarkerRole.FlagBase"/> markers into flag bases: one <see cref="FlagBase"/> per
    /// marker, on the marker's team (index 1 = A, 2 = B) with its radius as the capture radius. Game modes call this
    /// when the match is prepared.
    /// </summary>
    public static class FlagBaseSpawner
    {
        /// <summary>
        /// Spawns <paramref name="prefab"/> at every FlagBase marker under <paramref name="level"/>. Skips markers for a
        /// team that already has a base (one placed by hand) and markers with no team. Returns how many were spawned.
        /// </summary>
        public static int SpawnFromMarkers(LevelRoot level, FlagBase prefab) {
            if (level == null || prefab == null)
                return 0;

            var markers = new List<LevelMarker>();
            level.GetMarkers(LevelMarkerRole.FlagBase, markers);
            int spawned = 0;
            foreach (LevelMarker marker in markers) {
                var team = (TeamId)marker.Index;
                if (team is not (TeamId.A or TeamId.B)) {
                    Debug.LogWarning($"{marker.name}: a Flag Base marker needs index 1 (team A) or 2 (team B).", marker);
                    continue;
                }
                if (FlagBase.Of(team) != null)
                    continue;

                FlagBase flagBase = Object.Instantiate(prefab, marker.Position, Quaternion.identity, marker.transform);
                flagBase.name = $"Flag Base {team}";
                flagBase.Setup(team, marker.Radius);
                spawned++;
            }

            return spawned;
        }
    }
}
