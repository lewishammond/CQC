using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Ship;
using CQC.Game.ShipDefinition;
using CQC.Game.ShipSpawner;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using CQC.Game.Utils;
using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchSpawning
{
    /// <summary>
    /// Players take the starting spawner numbered with their player id; bots take the spawners left empty, lowest id
    /// first, and fly the ships the players picked in turn. In team modes everyone instead starts at their own team's
    /// spawners (then shared ones), wears the team colour and scores for the team. Modes wanting another layout supply their own
    /// <see cref="IMatchSpawnBehaviour"/>.
    /// </summary>
    public sealed class DefaultMatchSpawnBehaviour : IMatchSpawnBehaviour
    {
        private readonly IBotPilotInstaller m_BotPilots;

        /// <param name="botPilots">Makes bot ships fly. Without one, bots are spawned but sit idle.</param>
        public DefaultMatchSpawnBehaviour(IBotPilotInstaller botPilots = null)
        {
            m_BotPilots = botPilots;
        }

        public async Awaitable<MatchSpawnResult> SpawnAsync(MatchSpawnRequest request)
        {
            if (!request.LevelScene.IsValid() || !request.LevelScene.isLoaded)
                throw new InvalidOperationException("Player ships cannot be spawned before the level scene is loaded.");

            var result = new MatchSpawnResult();
            var spawners = MonoBehaviourUtils.FindMonoBehavioursInSceneThatImplements<IStartingSpawner>();
            var claimed = new HashSet<IStartingSpawner>();
            int total = request.Players.Count + request.Bots.Count;
            int done = 0;

            var teams = request.TeamBased ? CreateTeams(request.TeamNames) : null;

            // Reserved up front so a bot can never take a spawner a player is about to need.
            var playerSpawners = new IStartingSpawner[request.Players.Count];
            for (int i = 0; i < playerSpawners.Length; i++)
            {
                var player = request.Players[i].Player;
                playerSpawners[i] = teams != null
                    ? TakeTeamSpawner(spawners, claimed, request.Players[i].Team, $"player {player.PlayerID}")
                    : FindSpawnerForPlayer(player, spawners);
                claimed.Add(playerSpawners[i]);
            }

            try
            {
                for (int i = 0; i < request.Players.Count; i++)
                {
                    var choice = request.Players[i];
                    var ship = await ShipFactory.CreateAsync(choice.Ship, request.LevelScene, $"player {choice.Player.PlayerID}");
                    result.Ships.Add(ship);
                    result.ShipsByPlayer.Add(choice.Player, ship);
                    choice.Player.SpawnedShip = ship;
                    ShipFactory.AssignPilot(choice.Player, ship);
                    ShipOwner.Assign(ship, choice.Player.PlayerID);
                    // Registered up front, like bots, so announcements can name the pilot before their first kill.
                    if (MatchContext.Instance != null && !MatchContext.Instance.HasScoreable(choice.Player.PlayerID))
                        MatchContext.Instance.RegisterScoreable(choice.Player.PlayerID, choice.Player);
                    // The assigned team stays on the player between matches; only the colour follows the mode.
                    choice.Player.ShowsTeamColour = teams != null;
                    if (teams != null)
                        JoinTeam(ship, choice.Player.PlayerID, TeamFor(teams, choice.Team), choice.Player);
                    ColourOutline(ship, choice.Player.PlayerColor);
#if CQC_SIM_HARNESS
                    if (SimSpawnHooks.PlayerAutopilot?.Invoke(choice.Player) is { } autopilot)
                    {
                        ShipFactory.DisconnectInput(ship);
                        m_BotPilots?.Install(ship, autopilot);
                    }
#endif

                    request.OnProgress?.Invoke(++done / (float)total, ship.name);
                    await Awaitable.NextFrameAsync();

                    Place(ship, playerSpawners[i], choice.Player.PlayerID);
                    await Awaitable.NextFrameAsync();
                }

                for (int i = 0; i < request.Bots.Count; i++)
                {
                    var bot = request.Bots[i];
                    var definition = bot.Ship ?? (request.Players.Count > 0
                        ? request.Players[i % request.Players.Count].Ship
                        : throw new InvalidOperationException($"Bot {bot.Name} has no ship and there is no player's to borrow."));
                    var ship = await ShipFactory.CreateAsync(definition, request.LevelScene, $"bot {bot.Name}");
                    result.Ships.Add(ship);
                    result.BotShips.Add(ship);
                    RegisterBot(ship, definition, bot, i, teams);

                    request.OnProgress?.Invoke(++done / (float)total, ship.name);
                    await Awaitable.NextFrameAsync();

                    var spawner = teams != null
                        ? TakeTeamSpawner(spawners, claimed, bot.Team, bot.Name)
                        : TakeEmptySpawner(spawners, claimed, bot.Name);
                    claimed.Add(spawner);
                    Place(ship, spawner, 0);
                    await Awaitable.NextFrameAsync();
                }

                if (teams != null)
                    LogRoster(teams);
                return result;
            }
            catch
            {
                foreach (var ship in result.Ships)
                {
                    if (ship != null)
                        UnityEngine.Object.Destroy(ship);
                }

                throw;
            }
        }

        private static void ColourOutline(GameObject ship, Color colour)
        {
            var outline = ship.GetComponentInChildren<ShipOutline>(true);
            if (outline != null)
                outline.SetColour(colour);
        }

        private void RegisterBot(GameObject ship, IShipDefinition definition, BotRequest bot, int index, Team[] teams)
        {
            int shipId = ShipOwner.AllocateNonPlayerId();
            ShipOwner.Assign(ship, shipId);
            var team = teams != null ? TeamFor(teams, bot.Team) : null;
            var colour = team != null ? team.DisplayColor : BotColour(index);
            var scoreable = new BotScoreable(bot.Name, colour, index, definition);
            MatchContext.Instance?.RegisterScoreable(shipId, scoreable);
            if (team != null)
                JoinTeam(ship, shipId, team, scoreable);
            ColourOutline(ship, colour);
            ShipFactory.DisconnectInput(ship);

            if (m_BotPilots != null)
                m_BotPilots.Install(ship, bot);
            else
                Debug.LogWarning($"{nameof(DefaultMatchSpawnBehaviour)}: no {nameof(IBotPilotInstaller)}, so bot {bot.Name} will not fly.");
        }

        private static Team[] CreateTeams(IReadOnlyList<string> names) => new[]
        {
            new Team(TeamId.A, names != null && names.Count > 0 ? names[0] : "A"),
            new Team(TeamId.B, names != null && names.Count > 1 ? names[1] : "B"),
        };

        // Anyone left without a team (shouldn't happen) is put on A rather than fighting for no one.
        private static Team TeamFor(Team[] teams, TeamId id) => id == TeamId.B ? teams[1] : teams[0];

        private static void JoinTeam(GameObject ship, int shipId, Team team, IScoreable member)
        {
            team.Add(member);
            ShipTeam.Assign(ship, team.Id);
            MatchContext.Instance?.RegisterTeam(shipId, team);
        }

        /// <summary>The lowest-numbered free spawner at <paramref name="team"/>'s base, else a shared one, else any free
        /// one so the match can still start on a level with too few team spawners.</summary>
        private static IStartingSpawner TakeTeamSpawner(
            IEnumerable<IStartingSpawner> spawners, HashSet<IStartingSpawner> claimed, TeamId team, string who)
        {
            IStartingSpawner own = null, shared = null, other = null;
            foreach (var spawner in spawners)
            {
                if (claimed.Contains(spawner))
                    continue;
                if (spawner.Team == team)
                    own = Lowest(own, spawner);
                else if (spawner.Team == TeamId.None)
                    shared = Lowest(shared, spawner);
                else
                    other = Lowest(other, spawner);
            }

            var best = own ?? shared ?? other;
            if (best == null)
                throw new InvalidOperationException($"No empty starting spawner left for {who}.");
            if (best == other)
                TeamsDebug.Warn($"no free team {team} or shared spawner for {who}; starting at the other team's base " +
                                $"(spawner {best.StartingId}). Add more team {team} spawners to this level.");
            else
                TeamsDebug.Log($"{who} (team {team}) starts at {(best == own ? "own base" : "shared")} spawner {best.StartingId}.");
            return best;
        }

        private static void LogRoster(Team[] teams)
        {
            var text = new System.Text.StringBuilder("match roster:");
            foreach (var team in teams)
            {
                text.Append($"\n  {team.Id} \"{team.DisplayName}\" ({team.Members.Count}):");
                foreach (var member in team.Members)
                    text.Append(' ').Append(member.DisplayName).Append(';');
            }

            text.Append($"\n  friendly fire {(FriendlyFire.Enabled ? "ON" : "off")}");
            if (teams[0].Members.Count == 0 || teams[1].Members.Count == 0)
                TeamsDebug.Warn(text.Append("\n  one team is empty: check Bot Setup assignments.").ToString());
            else
                TeamsDebug.Log(text.ToString());
        }

        private static IStartingSpawner Lowest(IStartingSpawner current, IStartingSpawner candidate) =>
            current == null || candidate.StartingId < current.StartingId ? candidate : current;

        private static void Place(GameObject ship, IStartingSpawner spawner, int playerId)
        {
            if (!spawner.CanSpawnNow())
                throw new InvalidOperationException($"The spawner for {ship.name} (player {playerId}) is occupied.");

            spawner.SpawnShipStarting(ship);
            ShipFactory.ActivateLocked(ship);
        }

        private static IStartingSpawner FindSpawnerForPlayer(IPlayer player, IEnumerable<IStartingSpawner> spawners)
        {
            foreach (var spawner in spawners)
            {
                if (spawner.IsStartingSpawnerForPlayer(player))
                    return spawner;
            }

            throw new InvalidOperationException($"Did not find Spawner for {player.PlayerID}");
        }

        private static IStartingSpawner TakeEmptySpawner(
            IEnumerable<IStartingSpawner> spawners, HashSet<IStartingSpawner> claimed, string botName)
        {
            IStartingSpawner best = null;
            foreach (var spawner in spawners)
            {
                if (claimed.Contains(spawner))
                    continue;
                if (best == null || spawner.StartingId < best.StartingId)
                    best = spawner;
            }

            if (best == null)
                throw new InvalidOperationException($"No empty starting spawner left for bot {botName}.");

            claimed.Add(best);
            return best;
        }

        // Bots cycle through a few palette swatches so their scoreboard rows are told apart.
        private static Color BotColour(int index)
        {
            switch (index % 6)
            {
                case 0: return Superficial35Palette.Orange;
                case 1: return Superficial35Palette.Lime;
                case 2: return Superficial35Palette.Gold;
                case 3: return Superficial35Palette.Petal;
                case 4: return Superficial35Palette.Apricot;
                default: return Superficial35Palette.Green;
            }
        }
    }
}
