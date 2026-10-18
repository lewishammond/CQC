using System.Collections.Generic;
using CQC.Game.GameModes;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.MatchResults.Tests
{
    public sealed class MatchAwardPickerTests
    {
        private readonly List<Object> m_Created = new();

        private sealed class FakeStats : IMatchStats
        {
            private readonly Dictionary<(string, int), float> m_Values = new();

            public FakeStats Set(string stat, int pilot, float value)
            {
                m_Values[(stat, pilot)] = value;
                return this;
            }

            public bool TryGetStat(string statId, int pilotId, out float value)
                => m_Values.TryGetValue((statId, pilotId), out value);
        }

        [TearDown]
        public void TearDown()
        {
            foreach (var created in m_Created)
                Object.DestroyImmediate(created);
            m_Created.Clear();
        }

        private MatchAwardDefinition Award(string stat, MatchAwardRanking ranking = MatchAwardRanking.HighestWins)
        {
            var award = ScriptableObject.CreateInstance<MatchAwardDefinition>();
            var so = new SerializedObject(award);
            so.FindProperty("statId").stringValue = stat;
            so.FindProperty("ranking").enumValueIndex = (int)ranking;
            so.ApplyModifiedPropertiesWithoutUndo();
            m_Created.Add(award);
            return award;
        }

        private static ResultPilot Pilot(int id) => new(id, $"P{id}", Color.white);

        private static MatchResult Solo(params int[] ids)
        {
            var entries = new List<MatchResultEntry>();
            foreach (int id in ids)
                entries.Add(new MatchResultEntry(Pilot(id), 0f));
            return new MatchResult(MatchScoreFormat.Kills, entries);
        }

        [Test]
        public void GivesEachAwardToTheBestStat_LowestWinsWhenAsked()
        {
            var kills = Award("kills");
            var lap = Award("lap", MatchAwardRanking.LowestWins);
            var stats = new FakeStats().Set("kills", 1, 3).Set("kills", 2, 9).Set("lap", 1, 61).Set("lap", 2, 70);

            var awards = MatchAwardPicker.Pick(Solo(1, 2), new[] { kills, lap }, null, stats, 4);

            Assert.That(awards.Count, Is.EqualTo(2));
            Assert.That(awards[0].Pilot.Id, Is.EqualTo(2));
            Assert.That(awards[1].Pilot.Id, Is.EqualTo(1));
        }

        [Test]
        public void SkipsTiesAndMissingStats()
        {
            var kills = Award("kills");
            var speed = Award("speed");
            var stats = new FakeStats().Set("kills", 1, 5).Set("kills", 2, 5);

            var awards = MatchAwardPicker.Pick(Solo(1, 2), new[] { kills, speed }, null, stats, 4);

            Assert.That(awards, Is.Empty);
        }

        [Test]
        public void TeamMvpComesFirst_AndTheSameStatIsNotRepeated()
        {
            var kills = Award("kills");
            var streak = Award("streak");
            var result = new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry("Red", Color.red, new[] { Pilot(1), Pilot(2) }, 5f),
                new MatchResultEntry("Blue", Color.blue, new[] { Pilot(3) }, 2f),
            });
            var stats = new FakeStats().Set("kills", 1, 9).Set("kills", 2, 4).Set("kills", 3, 2)
                .Set("streak", 2, 6).Set("streak", 3, 1);

            var awards = MatchAwardPicker.Pick(result, new[] { kills, streak }, kills, stats, 4);

            Assert.That(awards[0], Is.InstanceOf<ITeamMvpAward>());
            Assert.That(awards[0].Pilot.Id, Is.EqualTo(1));
            Assert.That(awards[1], Is.InstanceOf<ITeamMvpAward>());
            // "Most kills" would repeat pilot 1's MVP card, so the streak award follows the MVPs.
            Assert.That(awards.Count, Is.EqualTo(3));
            Assert.That(awards[2].Pilot.Id, Is.EqualTo(2));
        }

        [Test]
        public void PrefersPilotsWithoutAnAward_UntilNobodyElseQualifies()
        {
            var kills = Award("kills");
            var streak = Award("streak");
            var stats = new FakeStats().Set("kills", 1, 9).Set("kills", 2, 1).Set("streak", 1, 7);

            var awards = MatchAwardPicker.Pick(Solo(1, 2), new[] { kills, streak }, null, stats, 4);

            Assert.That(awards.Count, Is.EqualTo(2));
            Assert.That(awards[0].Pilot.Id, Is.EqualTo(1));
            Assert.That(awards[1].Pilot.Id, Is.EqualTo(1));
        }
    }
}
