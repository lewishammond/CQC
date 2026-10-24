using System;
using System.Collections.Generic;
using CQC.Game.ShipDefinition;
using Game.Player;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace CQC.Game.MatchSpawning
{
    /// <summary>A joined player and the ship they picked.</summary>
    public readonly struct PlayerShipChoice
    {
        public readonly IPlayer Player;
        public readonly IShipDefinition Ship;

        public PlayerShipChoice(IPlayer player, IShipDefinition ship)
        {
            Player = player;
            Ship = ship;
        }
    }

    /// <summary>One bot from Bot Setup: its callsign and chosen difficulty.</summary>
    public readonly struct BotRequest
    {
        public readonly string Name;

        /// <summary>The bot's difficulty as chosen on Bot Setup: 0 Easy, 1 Normal, 2 Hard (the <c>BotDifficulty</c> order).</summary>
        public readonly int DifficultyLevel;

        public BotRequest(string name, int difficultyLevel)
        {
            Name = name;
            DifficultyLevel = difficultyLevel;
        }
    }

    /// <summary>Everyone a match has to put into the arena.</summary>
    public sealed class MatchSpawnRequest
    {
        public Scene LevelScene;
        public IReadOnlyList<PlayerShipChoice> Players;
        public IReadOnlyList<BotRequest> Bots;

        /// <summary>Reports spawn progress (0..1) with the name of the ship just made; may be null.</summary>
        public Action<float, string> OnProgress;
    }

    /// <summary>The ships a <see cref="IMatchSpawnBehaviour"/> made, all placed, active and locked until GO.</summary>
    public sealed class MatchSpawnResult
    {
        public readonly List<GameObject> Ships = new();
        public readonly Dictionary<IPlayer, GameObject> ShipsByPlayer = new();
        public readonly List<GameObject> BotShips = new();
    }

    /// <summary>
    /// How a game mode puts its combatants into the arena: which ships exist, which spawner each takes, and who flies
    /// them. A mode supplies one through <c>AbstractGameModeImplementation.CreateSpawnBehaviour</c>.
    /// </summary>
    public interface IMatchSpawnBehaviour
    {
        Awaitable<MatchSpawnResult> SpawnAsync(MatchSpawnRequest request);
    }

    /// <summary>
    /// Turns a freshly spawned bot ship into a flying AI: adds its pilot components and applies the bot's difficulty.
    /// Called before the ship is locked for the intro, so register the pilot with the ship's
    /// <c>ShipActivation.AddControl</c> to have it start and stop with the other controls.
    /// </summary>
    public interface IBotPilotInstaller
    {
        void Install(GameObject ship, BotRequest bot);
    }
}
