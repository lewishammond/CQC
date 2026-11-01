using UnityEngine;

namespace CQC.Game.Teams
{
    /// <summary>
    /// Tags a ship with its team for the match. Added at spawn in team modes only; a ship without one is on no team.
    /// In the Scene view each tagged ship shows its team as a coloured ring and label, so a wrong assignment is visible
    /// at a glance.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipTeam : MonoBehaviour
    {
        [SerializeField] private TeamId team;

        [SerializeField, Tooltip("Logs every friendly-fire drop and respawn pick with a [Teams] prefix. Shared by all ships.")]
        private bool verboseTeamLogs;

        public TeamId Team => team;

        public static TeamId Of(GameObject ship)
        {
            if (ship == null)
                return TeamId.None;
            var tag = ship.GetComponentInParent<ShipTeam>();
            return tag != null ? tag.team : TeamId.None;
        }

        public static void Assign(GameObject ship, TeamId team)
        {
            if (!ship.TryGetComponent(out ShipTeam tag))
                tag = ship.AddComponent<ShipTeam>();
            tag.team = team;
            tag.verboseTeamLogs = TeamsDebug.Verbose;
        }

        public static bool AreTeammates(GameObject a, GameObject b) => TeamIds.AreTeammates(Of(a), Of(b));

        private void OnValidate() => TeamsDebug.Verbose = verboseTeamLogs;

#if UNITY_EDITOR
        // Debug gizmo, so not bound to the palette.
        private void OnDrawGizmos()
        {
            var colour = team == TeamId.A ? Color.cyan : team == TeamId.B ? Color.red : Color.grey;
            UnityEditor.Handles.color = colour;
            UnityEditor.Handles.DrawWireDisc(transform.position, Vector3.forward, 2f);
            UnityEditor.Handles.Label(transform.position + Vector3.up * 2.5f, $"Team {team}");
        }
#endif
    }
}
