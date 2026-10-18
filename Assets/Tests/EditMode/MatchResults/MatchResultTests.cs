using CQC.Game.GameModes;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.MatchResults.Tests
{
    public sealed class MatchResultTests
    {
        private static ResultPilot Pilot(int id) => new(id, $"P{id}", Color.white);

        [Test]
        public void MostFirst_ForScoreFormats()
        {
            var result = new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry(Pilot(1), 3f),
                new MatchResultEntry(Pilot(2), 9f),
                new MatchResultEntry(Pilot(3), 5f),
            });

            Assert.That(result.Entries[0].Pilots[0].Id, Is.EqualTo(2));
            Assert.That(result.Entries[1].Pilots[0].Id, Is.EqualTo(3));
            Assert.That(result.Entries[2].Placement, Is.EqualTo(3));
        }

        [Test]
        public void FastestFirst_AndDidNotFinishLast_ForFinishTime()
        {
            var result = new MatchResult(MatchScoreFormat.FinishTime, new[]
            {
                new MatchResultEntry(Pilot(1), 0f, isOut: true),
                new MatchResultEntry(Pilot(2), 80f),
                new MatchResultEntry(Pilot(3), 62.5f),
            });

            Assert.That(result.Entries[0].Pilots[0].Id, Is.EqualTo(3));
            Assert.That(result.Entries[2].Pilots[0].Id, Is.EqualTo(1));
            Assert.That(MatchResult.BarFill(result, result.Entries[0]), Is.EqualTo(1f));
            Assert.That(MatchResult.BarFill(result, result.Entries[2]), Is.EqualTo(0f));
        }

        [Test]
        public void TiesSharePlacement_AndCountAsDraw()
        {
            var result = new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry(Pilot(1), 4f),
                new MatchResultEntry(Pilot(2), 4f),
                new MatchResultEntry(Pilot(3), 1f),
            });

            Assert.That(result.Entries[0].Placement, Is.EqualTo(1));
            Assert.That(result.Entries[1].Placement, Is.EqualTo(1));
            Assert.That(result.Entries[2].Placement, Is.EqualTo(3));
            Assert.That(MatchResult.IsDraw(result), Is.True);
        }

        [Test]
        public void Lives_OutRanksBySurvivalTime()
        {
            var result = new MatchResult(MatchScoreFormat.Lives, new[]
            {
                new MatchResultEntry(Pilot(1), 0f, isOut: true, tiebreak: 30f),
                new MatchResultEntry(Pilot(2), 0f, isOut: true, tiebreak: 90f),
                new MatchResultEntry(Pilot(3), 2f),
            });

            Assert.That(result.Entries[0].Pilots[0].Id, Is.EqualTo(3));
            Assert.That(result.Entries[1].Pilots[0].Id, Is.EqualTo(2));
            Assert.That(result.Entries[2].Placement, Is.EqualTo(3));
        }

        [Test]
        public void MixingPilotsAndTeams_Throws()
        {
            Assert.That(() => new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry(Pilot(1), 1f),
                new MatchResultEntry("Team", Color.red, new[] { Pilot(2) }, 1f),
            }), Throws.ArgumentException);
        }
    }
}
