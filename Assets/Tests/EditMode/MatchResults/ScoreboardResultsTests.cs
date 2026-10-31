using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.GameModes.Modes.Rules;
using Game.Player;
using NUnit.Framework;
using Unity.PlatformToolkit;
using UnityEngine;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.MatchResults.Tests
{
    public sealed class ScoreboardResultsTests
    {
        [Test]
        public void RanksPlayersFromIntScoreboard_IncludingThoseWhoNeverScored()
        {
            var a = new FakePlayer(1, "ACE");
            var b = new FakePlayer(2, "ZAP");
            var c = new FakePlayer(3, "MAX");
            var scoreboard = new IntScoreboard();
            scoreboard.Add(a, 2);
            scoreboard.Add(b, 5);

            var result = ScoreboardResults.Create(scoreboard, MatchScoreFormat.Kills, new IScoreable[] { a, b, c });

            Assert.That(result.Entries[0].Name, Is.EqualTo("ZAP"));
            Assert.That(result.Entries[0].Value, Is.EqualTo(5f));
            Assert.That(result.Entries[2].Name, Is.EqualTo("MAX"));
            Assert.That(result.Entries[2].Value, Is.EqualTo(0f));
            Assert.That(result.Entries[0].Pilots[0].Id, Is.EqualTo(2));
        }

        [Test]
        public void FinishTime_NoScoreMeansDidNotFinish()
        {
            var a = new FakePlayer(1, "ACE");
            var b = new FakePlayer(2, "ZAP");
            var scoreboard = new FloatScoreboard();
            scoreboard.Add(b, 71.2f);

            var result = ScoreboardResults.Create(scoreboard, MatchScoreFormat.FinishTime, new IScoreable[] { a, b });

            Assert.That(result.Entries[0].Name, Is.EqualTo("ZAP"));
            Assert.That(result.Entries[1].IsOut, Is.True);
        }

        [Test]
        public void TeamParticipants_GiveTeamResultsWithTheirPilots()
        {
            var a = new FakePlayer(1, "ACE");
            var b = new FakePlayer(2, "ZAP");
            var c = new FakePlayer(3, "MAX");
            var blue = new FakeTeam("BLUE", new IPlayer[] { a, c });
            var red = new FakeTeam("RED", new IPlayer[] { b });
            var scoreboard = new IntScoreboard();
            scoreboard.Add(red, 4);
            scoreboard.Add(blue, 6);

            var result = ScoreboardResults.Create(scoreboard, MatchScoreFormat.Kills, new IScoreable[] { red, blue });

            Assert.That(result.IsTeamResult, Is.True);
            Assert.That(result.Entries[0].Name, Is.EqualTo("BLUE"));
            Assert.That(result.Entries[0].Pilots.Count, Is.EqualTo(2));
        }

        private sealed class FakePlayer : IPlayer
        {
            public FakePlayer(int id, string name)
            {
                PlayerID = id;
                PilotName = name;
            }

            public event Action PlayerInfoUpdated;
            public int PlayerID { get; private set; }
            public InputUser InputUser => default;
            public IAccount Account => null;
            public string PilotName { get; set; }
            public Color PlayerColor { get; set; } = Color.white;
            public GameObject SpawnedShip { get; set; }
            public CQC.Game.ShipDefinition.IShipDefinition SelectedShip { get; set; }

            void IPlayer.SetPlayerID(int playerID)
            {
                PlayerID = playerID;
                PlayerInfoUpdated?.Invoke();
            }
        }

        private sealed class FakeTeam : ITeam
        {
            public FakeTeam(string name, IReadOnlyList<IPlayer> members)
            {
                DisplayName = name;
                Members = members;
            }

            public string DisplayName { get; }
            public Color DisplayColor => Color.blue;
            public IReadOnlyList<IScoreable> Members { get; }
        }
    }
}
