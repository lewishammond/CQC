#if UNITY_EDITOR
using CQC.Game.Maps;
using CQC.Game.UI.Palette;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Levels
{
    public partial class LevelMarker
    {
        private void OnDrawGizmos()
        {
            Color colour = MarkerColour(role, index);
            Handles.color = colour;
            Handles.DrawWireDisc(transform.position, Vector3.forward, radius, 2f);
            colour.a = 0.08f;
            Handles.color = colour;
            Handles.DrawSolidDisc(transform.position, Vector3.forward, radius);
            Handles.Label(transform.position + Vector3.up * radius, MarkerLabel(role, index));
        }

        /// <summary>The Scene-view label of a marker, e.g. "Hill 1" (King of the Hill zone, index 0) or "Flag Base A".</summary>
        public static string MarkerLabel(LevelMarkerRole role, int index)
        {
            string roleName = ObjectNames.NicifyVariableName(role.ToString());
            if (role == LevelMarkerRole.FlagBase)
                return index is 1 or 2 ? $"{roleName} {(index == 1 ? "A" : "B")}" : $"{roleName} (no team)";
            if (role == LevelMarkerRole.ObjectiveZone)
                return $"Hill {index + 1}";
            return $"{roleName} {index}";
        }

        /// <summary>
        /// The colour the editor draws a marker in. Flag bases take their team's colour (index 1 = A blue, 2 = B red,
        /// as team spawners); other roles use <see cref="RoleColour"/>.
        /// </summary>
        public static Color MarkerColour(LevelMarkerRole role, int index)
        {
            if (role == LevelMarkerRole.FlagBase)
                return index switch
                {
                    1 => Superficial35Palette.Blue,
                    2 => Superficial35Palette.Red,
                    _ => Superficial35Palette.Mist,
                };
            return RoleColour(role);
        }

        /// <summary>The colour the editor draws markers of <paramref name="role"/> in.</summary>
        public static Color RoleColour(LevelMarkerRole role) => role switch
        {
            LevelMarkerRole.ObjectiveZone => Superficial35Palette.Gold,
            LevelMarkerRole.Checkpoint => Superficial35Palette.Cyan,
            LevelMarkerRole.FlagBase => Superficial35Palette.Red,
            _ => Superficial35Palette.Mist,
        };
    }
}
#endif
