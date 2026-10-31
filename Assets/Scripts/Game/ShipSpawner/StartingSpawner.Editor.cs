#if UNITY_EDITOR
using CQC.Game.UI.Palette;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    [NoAutoStaticsCleanup] // Editor-only, immutable colour table.
    public partial class StartingSpawner
    {
        private static readonly Color[] s_PlayerColours =
        {
            Superficial35Palette.Cyan, Superficial35Palette.Red, Superficial35Palette.Green, Superficial35Palette.Gold,
            Superficial35Palette.Petal, Superficial35Palette.Orange, Superficial35Palette.Mint, Superficial35Palette.Pink,
        };

        /// <summary>The editor colour for player <paramref name="playerId"/> (1–8).</summary>
        public static Color PlayerColour(int playerId) => s_PlayerColours[Mathf.Clamp(playerId - 1, 0, s_PlayerColours.Length - 1)];

        protected override void OnDrawGizmos()
        {
            // Team bases draw in their team's colour and say which team; shared spawners keep the player colour.
            var colour = TeamGizmoColour(PlayerColour(startingSpawnerForPlayerId));
            DrawShipArrow(transform.position, transform.right, colour, 1f);
            var style = new GUIStyle(EditorStyles.boldLabel) { normal = { textColor = colour } };
            string label = Team == CQC.Game.Teams.TeamId.None ? $"P{startingSpawnerForPlayerId}" : $"P{startingSpawnerForPlayerId} {Team}";
            Handles.Label(transform.position + Vector3.up * 1.1f + Vector3.left * 0.2f, label, style);
        }
    }
}
#endif
