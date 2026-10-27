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
            Color colour = RoleColour(role);
            Handles.color = colour;
            Handles.DrawWireDisc(transform.position, Vector3.forward, radius, 2f);
            colour.a = 0.08f;
            Handles.color = colour;
            Handles.DrawSolidDisc(transform.position, Vector3.forward, radius);
            Handles.Label(transform.position + Vector3.up * radius, $"{ObjectNames.NicifyVariableName(role.ToString())} {index}");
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
