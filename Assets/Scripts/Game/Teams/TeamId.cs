namespace CQC.Game.Teams
{
    /// <summary>Which side a ship or pilot is on. Team modes always have exactly two teams.</summary>
    public enum TeamId
    {
        /// <summary>No team: free-for-all modes, or a spawner any team may use.</summary>
        None = 0,
        A = 1,
        B = 2
    }

    public static class TeamIds
    {
        public const int Count = 2;

        /// <summary>A for even indices, B for odd: the default alternating split.</summary>
        public static TeamId Alternate(int index) => index % 2 == 0 ? TeamId.A : TeamId.B;

        public static TeamId Other(TeamId team) => team switch {
            TeamId.A => TeamId.B,
            TeamId.B => TeamId.A,
            _ => TeamId.None
        };

        /// <summary>True when both are on the same real team. Two <see cref="TeamId.None"/> ships are not teammates.</summary>
        public static bool AreTeammates(TeamId a, TeamId b) => a != TeamId.None && a == b;
    }
}
