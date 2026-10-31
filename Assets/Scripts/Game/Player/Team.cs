using System.Collections.Generic;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using UnityEngine;

namespace Game.Player
{
    /// <summary>One of the two sides in a team mode. Scores as a single entry; its members are players and bots.</summary>
    public sealed class Team : ITeam
    {
        private readonly List<IScoreable> m_Members = new();

        /// <param name="displayName">Already localised, e.g. from the UI table's Team.Blue.</param>
        public Team(TeamId id, string displayName)
        {
            Id = id;
            DisplayName = displayName;
            DisplayColor = ColourOf(id);
        }

        public TeamId Id { get; }
        public string DisplayName { get; }
        public Color DisplayColor { get; }
        public IReadOnlyList<IScoreable> Members => m_Members;

        public void Add(IScoreable member)
        {
            if (member != null && !m_Members.Contains(member))
                m_Members.Add(member);
        }

        /// <summary>The colour every member of <paramref name="id"/> wears: outline, HUD, join slot, results.</summary>
        public static Color ColourOf(TeamId id) => id switch {
            TeamId.A => Superficial35Palette.Blue,
            TeamId.B => Superficial35Palette.Red,
            _ => Superficial35Palette.White
        };

        /// <summary>String table key (UI table) for the team's name.</summary>
        public static string NameKey(TeamId id) => id == TeamId.B ? "Team.Red" : "Team.Blue";
    }
}
