using System;
using CQC.Game.Loading;
using Game.Player;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>Running totals for one bot across the session.</summary>
    [Serializable]
    public sealed class BotCareerStats
    {
        public int Matches;
        public int Wins;
        public int Kills;
        public int Deaths;

        public void RecordMatch(bool won, int kills, int deaths)
        {
            Matches++;
            if (won)
                Wins++;
            Kills += kills;
            Deaths += deaths;
        }
    }

    /// <summary>
    /// A bot in the match: its callsign, colour and ship. Kept by the <see cref="BotDatabase"/> for the whole session, so
    /// the same callsign keeps its id, colour and stats from match to match. Not a player: it never appears in the
    /// player database.
    /// </summary>
    public sealed class BotParticipant : IParticipant
    {
        internal BotParticipant(int id, string name, Color color)
        {
            ParticipantId = id;
            Name = name;
            Color = color;
        }

        public int ParticipantId { get; }
        public string Name { get; }
        public Color Color { get; internal set; }
        public BotDifficulty Difficulty { get; internal set; }
        /// <summary>Whether this bot's results are ranked with the players' (the Bot Setup screen's setting).</summary>
        public bool CountsForLeaderboard { get; internal set; }
        public BotCareerStats Stats { get; } = new();
        public GameObject Ship { get; internal set; }
        public BotAgent Agent { get; internal set; }

        public bool IsBot => true;
        GameObject IParticipant.ParticipantShip => Ship;
        string IScoreable.DisplayName => Name;
        Color IScoreable.DisplayColor => Color;

        public override string ToString() => $"{Name} (bot {ParticipantId}, {Difficulty})";
    }
}
