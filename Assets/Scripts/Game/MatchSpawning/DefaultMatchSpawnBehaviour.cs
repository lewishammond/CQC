using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Ship;
using CQC.Game.ShipDefinition;
using CQC.Game.ShipSpawner;
using CQC.Game.UI.Palette;
using CQC.Game.Utils;
using Game.Player;
using UnityEngine;

namespace CQC.Game.MatchSpawning
{
    /// <summary>
    /// Players take the starting spawner numbered with their player id; bots take the spawners left empty, lowest id
    /// first, and fly the ships the players picked in turn. Modes wanting another layout supply their own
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

            // Reserved up front so a bot can never take a spawner a player is about to need.
            var playerSpawners = new IStartingSpawner[request.Players.Count];
            for (int i = 0; i < playerSpawners.Length; i++)
            {
                playerSpawners[i] = FindSpawnerForPlayer(request.Players[i].Player, spawners);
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
                    ColourOutline(ship, choice.Player.PlayerColor);

                    request.OnProgress?.Invoke(++done / (float)total, ship.name);
                    await Awaitable.NextFrameAsync();

                    Place(ship, playerSpawners[i], choice.Player.PlayerID);
                    await Awaitable.NextFrameAsync();
                }

                for (int i = 0; i < request.Bots.Count; i++)
                {
                    var bot = request.Bots[i];
                    var definition = request.Players[i % request.Players.Count].Ship;
                    var ship = await ShipFactory.CreateAsync(definition, request.LevelScene, $"bot {bot.Name}");
                    result.Ships.Add(ship);
                    result.BotShips.Add(ship);
                    RegisterBot(ship, definition, bot, i);

                    request.OnProgress?.Invoke(++done / (float)total, ship.name);
                    await Awaitable.NextFrameAsync();

                    Place(ship, TakeEmptySpawner(spawners, claimed, bot.Name), 0);
                    await Awaitable.NextFrameAsync();
                }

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

        private void RegisterBot(GameObject ship, IShipDefinition definition, BotRequest bot, int index)
        {
            int shipId = ShipOwner.AllocateNonPlayerId();
            ShipOwner.Assign(ship, shipId);
            MatchContext.Instance?.RegisterScoreable(shipId, new BotScoreable(bot.Name, BotColour(index), index, definition));
            ColourOutline(ship, BotColour(index));
            ShipFactory.DisconnectInput(ship);

            if (m_BotPilots != null)
                m_BotPilots.Install(ship, bot);
            else
                Debug.LogWarning($"{nameof(DefaultMatchSpawnBehaviour)}: no {nameof(IBotPilotInstaller)}, so bot {bot.Name} will not fly.");
        }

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
