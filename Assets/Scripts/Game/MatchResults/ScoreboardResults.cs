using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchResults
{
    /// <summary>Turns a game mode's <see cref="IScoreboard"/> into a ranked <see cref="MatchResult"/>.</summary>
    public static class ScoreboardResults
    {
        /// <summary>
        /// Ranks every participant by their scoreboard score. Participants who never scored count as 0, except with
        /// <see cref="MatchScoreFormat.FinishTime"/>, where no time means they didn't finish. <see cref="ITeam"/>
        /// participants give team results; anything else is scored as a pilot.
        /// </summary>
        /// <param name="isOut">Optional: participants out of the match (e.g. no lives left).</param>
        /// <param name="tiebreak">Optional: breaks equal scores, higher first (e.g. seconds survived).</param>
        /// <param name="ships">Optional: each pilot's loaded ship sprite (players and bots), shown beside their callsign.</param>
        public static MatchResult Create(IScoreboard scoreboard, MatchScoreFormat format,
            IReadOnlyList<IScoreable> participants, Func<IScoreable, bool> isOut = null,
            Func<IScoreable, float> tiebreak = null, Func<IScoreable, Sprite> ships = null)
        {
            if (scoreboard == null)
                throw new ArgumentNullException(nameof(scoreboard));
            if (participants == null || participants.Count == 0)
                throw new ArgumentException("Give every pilot or team that took part.", nameof(participants));

            var scores = new Dictionary<IScoreable, float>();
            scoreboard.ReadScores(scores);

            var entries = new List<MatchResultEntry>(participants.Count);
            for (int i = 0; i < participants.Count; i++)
            {
                var participant = participants[i];
                bool scored = scores.TryGetValue(participant, out float value);
                bool outOfMatch = (format == MatchScoreFormat.FinishTime && !scored) ||
                                  (isOut != null && isOut(participant));
                float tie = tiebreak != null ? tiebreak(participant) : 0f;

                if (participant is ITeam team)
                {
                    var pilots = new List<ResultPilot>(team.Members.Count);
                    for (int m = 0; m < team.Members.Count; m++)
                    {
                        var member = team.Members[m];
                        pilots.Add(member switch
                        {
                            IPlayer player => ResultPilot.From(player, ships?.Invoke(player)),
                            BotScoreable bot => ResultPilot.From(bot, ships?.Invoke(bot)),
                            _ => new ResultPilot(-2000 - i * 16 - m, member.DisplayName, member.DisplayColor),
                        });
                    }
                    entries.Add(new MatchResultEntry(team.DisplayName, team.DisplayColor, pilots, value, outOfMatch, tie));
                }
                else
                {
                    var pilot = participant switch
                    {
                        IPlayer player => ResultPilot.From(player, ships?.Invoke(player)),
                        BotScoreable bot => ResultPilot.From(bot, ships?.Invoke(bot)),
                        _ => new ResultPilot(-1000 - i, participant.DisplayName, participant.DisplayColor),
                    };
                    entries.Add(new MatchResultEntry(pilot, value, outOfMatch, tie));
                }
            }
            return new MatchResult(format, entries);
        }
    }
}
