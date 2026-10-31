using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.MatchResults;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem.Users;
using PlayerTeam = Game.Player.Team;

namespace CQC.Game.Teams.Tests
{
    public sealed class TeamsTests
    {
        [TearDown]
        public void TearDown() => FriendlyFire.Enabled = false;

        [Test]
        public void AlternateSplitsSlotsAcrossBothTeams()
        {
            Assert.That(TeamIds.Alternate(0), Is.EqualTo(TeamId.A));
            Assert.That(TeamIds.Alternate(1), Is.EqualTo(TeamId.B));
            Assert.That(TeamIds.Alternate(2), Is.EqualTo(TeamId.A));
        }

        [Test]
        public void NoTeamShipsAreNeverTeammates()
        {
            Assert.That(TeamIds.AreTeammates(TeamId.None, TeamId.None), Is.False);
            Assert.That(TeamIds.AreTeammates(TeamId.A, TeamId.A), Is.True);
            Assert.That(TeamIds.AreTeammates(TeamId.A, TeamId.B), Is.False);
        }

        [Test]
        public void FriendlyFireOffBlocksTeammatesOnly()
        {
            var victim = Ship(TeamId.A);
            var teammate = Ship(TeamId.A);
            var enemy = Ship(TeamId.B);
            try
            {
                FriendlyFire.Enabled = false;
                Assert.That(FriendlyFire.Blocks(victim, teammate), Is.True);
                Assert.That(FriendlyFire.Blocks(victim, enemy), Is.False);
                Assert.That(FriendlyFire.Blocks(victim, victim), Is.False, "self-damage always lands");
                Assert.That(FriendlyFire.Blocks(victim, null), Is.False, "walls always hurt");

                FriendlyFire.Enabled = true;
                Assert.That(FriendlyFire.Blocks(victim, teammate), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(victim);
                Object.DestroyImmediate(teammate);
                Object.DestroyImmediate(enemy);
            }
        }

        [Test]
        public void PlayerWearsTeamColourOnlyWhileShowingIt()
        {
            var player = new global::Game.Player.Player(1, default(InputUser));
            var own = player.PlayerColor;
            player.Team = TeamId.B;
            Assert.That(player.PlayerColor, Is.EqualTo(own));

            player.ShowsTeamColour = true;
            Assert.That(player.PlayerColor, Is.EqualTo(PlayerTeam.ColourOf(TeamId.B)));

            player.ShowsTeamColour = false;
            Assert.That(player.PlayerColor, Is.EqualTo(own));
            Assert.That(player.Team, Is.EqualTo(TeamId.B), "the assigned team is kept for the next team match");
        }

        [Test]
        public void UnassignedBotsContinueTheAlternationAfterThePlayers()
        {
            var bots = new BotSettings();
            bots.SetCount(2);
            Assert.That(bots.BotTeamOf(0, playerCount: 1), Is.EqualTo(TeamId.B));
            Assert.That(bots.BotTeamOf(1, playerCount: 1), Is.EqualTo(TeamId.A));

            bots.SetTeam(0, TeamId.A);
            Assert.That(bots.BotTeamOf(0, playerCount: 1), Is.EqualTo(TeamId.A));
            Assert.That(bots.Clone().BotTeamOf(0, playerCount: 1), Is.EqualTo(TeamId.A));
        }

        [Test]
        public void EveryTeamMemberKeepsTheTeamsPlaylistPoints()
        {
            // Solo match: pilot 1 wins outright. Team match: pilots 1 and 2 win as a team, pilot 3 loses.
            var standings = new PlaylistStandings(2, new PlacementPoints(8, 4, 2));
            standings.Record(new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry(Pilot(1), 5),
                new MatchResultEntry(Pilot(2), 3),
                new MatchResultEntry(Pilot(3), 1),
            }));
            standings.Record(new MatchResult(MatchScoreFormat.Kills, new[]
            {
                new MatchResultEntry("Blue Team", PlayerTeam.ColourOf(TeamId.A), new[] { Pilot(1), Pilot(2) }, 10, false, 0f),
                new MatchResultEntry("Red Team", PlayerTeam.ColourOf(TeamId.B), new[] { Pilot(3) }, 4, false, 0f),
            }));

            Assert.That(TotalOf(standings, 1), Is.EqualTo(8 + 8));
            Assert.That(TotalOf(standings, 2), Is.EqualTo(4 + 8));
            Assert.That(TotalOf(standings, 3), Is.EqualTo(2 + 4));
        }

        private static ResultPilot Pilot(int id) => new(id, $"P{id}", Color.white);

        private static int TotalOf(PlaylistStandings standings, int pilotId)
        {
            foreach (var row in standings.Rows)
            {
                if (row.Pilot.Id == pilotId)
                    return row.Total;
            }
            Assert.Fail($"No standing for pilot {pilotId}.");
            return 0;
        }

        private static GameObject Ship(TeamId team)
        {
            var ship = new GameObject($"ship {team}");
            ShipTeam.Assign(ship, team);
            return ship;
        }
    }
}
