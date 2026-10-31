using UnityEngine;

namespace CQC.Game.Teams
{
    /// <summary>
    /// Tags a ship with its team for the match. Added at spawn in team modes only; a ship without one is on no team.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipTeam : MonoBehaviour
    {
        [SerializeField] private TeamId team;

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
        }

        public static bool AreTeammates(GameObject a, GameObject b) => TeamIds.AreTeammates(Of(a), Of(b));
    }
}
