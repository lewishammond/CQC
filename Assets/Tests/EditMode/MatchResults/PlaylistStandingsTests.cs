using CQC.Game.GameModes;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.MatchResults.Tests
{
    public sealed class PlaylistStandingsTests
    {
        private static ResultPilot Pilot(int id) => new(id, $"P{id}", Color.white);

        private static MatchResult Kills(params (int Id, float Kills)[] scores)
        {
            var entries = new MatchResultEntry[scores.Length];
            for (int i = 0; i < scores.Length; i++)
                entries[i] = new MatchResultEntry(Pilot(scores[i].Id), scores[i].Kills);
            return new MatchResult(MatchScoreFormat.Kills, entries);
        }

        [Test]
        public void Record_GivesPlacementPoints()
        {
            var standings = new PlaylistStandings(3, new PlacementPoints(10, 6, 4));

            standings.Record(Kills((1, 2f), (2, 8f), (3, 5f)));

            Assert.That(standings.Rows[0].Pilot.Id, Is.EqualTo(2));
            Assert.That(standings.Rows[0].Total, Is.EqualTo(10));
            Assert.That(standings.Rows[1].Total, Is.EqualTo(6));
            Assert.That(standings.Rows[2].Total, Is.EqualTo(4));
        }

        [Test]
        public void Record_TracksPlaceChanges()
        {
            var standings = new PlaylistStandings(3, new PlacementPoints(10, 6, 4));
            standings.Record(Kills((1, 9f), (2, 5f), (3, 1f)));

            // Pilot 3 wins the second match and climbs from 3rd to joint 1st (14 each), listed after the old leader.
            standings.Record(Kills((1, 0f), (2, 1f), (3, 9f)));

            var three = Find(standings, 3);
            Assert.That(three.LastPoints, Is.EqualTo(10));
            Assert.That(three.PreviousTotal, Is.EqualTo(4));
            Assert.That(three.PreviousPlacement, Is.EqualTo(3));
            Assert.That(three.Placement, Is.EqualTo(1));
            Assert.That(standings.PreviousOrder[2].Pilot.Id, Is.EqualTo(3));
            Assert.That(standings.Rows[0].Pilot.Id, Is.EqualTo(1));
            Assert.That(standings.Rows[1].Pilot.Id, Is.EqualTo(3));
            Assert.That(standings.Rows[2].Placement, Is.EqualTo(3));
        }

        [Test]
        public void TeamMatch_GivesEveryMemberTheTeamPoints()
        {
            var standings = new PlaylistStandings(2, new PlacementPoints(10, 6));
            var result = new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry("Blue", Color.blue, new[] { Pilot(1), Pilot(3) }, 3f),
                new MatchResultEntry("Red", Color.red, new[] { Pilot(2), Pilot(4) }, 7f),
            });

            standings.Record(result);

            Assert.That(Find(standings, 2).Total, Is.EqualTo(10));
            Assert.That(Find(standings, 4).Total, Is.EqualTo(10));
            Assert.That(Find(standings, 1).Total, Is.EqualTo(6));
            Assert.That(Find(standings, 2).Placement, Is.EqualTo(1));
            Assert.That(Find(standings, 4).Placement, Is.EqualTo(1));
        }

        [Test]
        public void Record_KeepsEachPilotsPlacementPerMatch_AndCountsWins()
        {
            var standings = new PlaylistStandings(3);
            standings.Record(Kills((1, 9f), (2, 5f)));
            standings.Record(Kills((1, 1f), (2, 5f), (3, 7f)));
            standings.Record(Kills((1, 6f), (2, 6f), (3, 0f)));

            Assert.That(Find(standings, 1).MatchPlacements, Is.EqualTo(new[] { 1, 3, 1 }));
            Assert.That(Find(standings, 2).MatchPlacements, Is.EqualTo(new[] { 2, 2, 1 }));
            // Pilot 3 missed the first match.
            Assert.That(Find(standings, 3).MatchPlacements, Is.EqualTo(new[] { 0, 1, 3 }));
            Assert.That(Find(standings, 1).Wins, Is.EqualTo(2));
            Assert.That(Find(standings, 2).Wins, Is.EqualTo(1));
        }

        [Test]
        public void Record_AfterLastMatch_Throws()
        {
            var standings = new PlaylistStandings(1);
            standings.Record(Kills((1, 1f)));

            Assert.That(standings.IsComplete, Is.True);
            Assert.That(() => standings.Record(Kills((1, 1f))), Throws.InvalidOperationException);
        }

        [Test]
        public void PlacementPoints_PastTheEnd_UseTheLastValue()
        {
            var points = new PlacementPoints(10, 6, 4, 2);

            Assert.That(points.PointsFor(1, 8), Is.EqualTo(10));
            Assert.That(points.PointsFor(7, 8), Is.EqualTo(2));
        }

        private static IPlaylistStanding Find(PlaylistStandings standings, int id)
        {
            foreach (var row in standings.Rows)
            {
                if (row.Pilot.Id == id)
                    return row;
            }
            return null;
        }
    }
}
