using CQC.Game.GameModes;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.MatchResults.Tests
{
    public sealed class PlaylistInsightsTests
    {
        private static MatchResult Kills(params (int Id, float Kills)[] scores)
        {
            var entries = new MatchResultEntry[scores.Length];
            for (int i = 0; i < scores.Length; i++)
                entries[i] = new MatchResultEntry(new ResultPilot(scores[i].Id, $"P{scores[i].Id}", Color.white), scores[i].Kills);
            return new MatchResult(MatchScoreFormat.Kills, entries);
        }

        [Test]
        public void Leader_IsMatchPoint_WhenWinningNextClinches()
        {
            var standings = new PlaylistStandings(3, new PlacementPoints(10, 6));
            standings.Record(Kills((1, 9f), (2, 1f)));
            standings.Record(Kills((1, 9f), (2, 1f)));

            // 20 v 12 with one match left: still catchable, but winning it seals the playlist.
            Assert.That(PlaylistInsights.Leader(standings), Is.EqualTo(LeaderState.MatchPoint));
        }

        [Test]
        public void Leader_IsUncatchable_WhenTheLeadBeatsEveryPointLeft()
        {
            var standings = new PlaylistStandings(3, new PlacementPoints(10, 0));
            standings.Record(Kills((1, 9f), (2, 1f)));
            standings.Record(Kills((1, 9f), (2, 1f)));

            Assert.That(PlaylistInsights.Leader(standings), Is.EqualTo(LeaderState.Uncatchable));
        }

        [Test]
        public void Leader_IsOpen_EarlyOrWhenTied()
        {
            var early = new PlaylistStandings(5, new PlacementPoints(10, 6));
            early.Record(Kills((1, 9f), (2, 1f)));
            Assert.That(PlaylistInsights.Leader(early), Is.EqualTo(LeaderState.Open));

            var tied = new PlaylistStandings(3, new PlacementPoints(10, 6));
            tied.Record(Kills((1, 4f), (2, 4f)));
            Assert.That(PlaylistInsights.Leader(tied), Is.EqualTo(LeaderState.Open));
        }

        [Test]
        public void Rivalry_FindsTheHighestCloseGap()
        {
            var standings = new PlaylistStandings(4, new PlacementPoints(10, 6, 4));
            standings.Record(Kills((1, 9f), (2, 5f), (3, 1f)));

            Assert.That(PlaylistInsights.TryGetRivalry(standings, 3, out var chaser, out var ahead, out int gap), Is.True);
            Assert.That(ahead.Pilot.Id, Is.EqualTo(2));
            Assert.That(chaser.Pilot.Id, Is.EqualTo(3));
            Assert.That(gap, Is.EqualTo(2));
            Assert.That(PlaylistInsights.TryGetRivalry(standings, 1, out _, out _, out _), Is.False);
        }
    }
}
