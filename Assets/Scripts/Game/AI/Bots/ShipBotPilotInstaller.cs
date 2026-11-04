using CQC.Game.AI.Ship;
using CQC.Game.AI.Ship.Modes;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.MatchSpawning;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>
    /// Makes a spawned bot ship fly: adds the Utility AI agent (core brain plus the game mode's layer from
    /// <see cref="BotRequest.BrainLayer"/>), sensing, threat memory and the pilot, and applies the bot's difficulty.
    /// Assign it on a game mode implementation's Bot Pilot Installer field.
    /// </summary>
    [CreateAssetMenu(fileName = "ShipBotPilotInstaller", menuName = "CQC/AI/Ship Bot Pilot Installer")]
    public sealed class ShipBotPilotInstaller : BotPilotInstallerAsset
    {
        [SerializeField, Tooltip("The brain every bot runs. The game mode's layer is merged into it.")]
        private UtilityGraphAsset coreBrain;

        [SerializeField] private ShipPilotProfile profile;

        [SerializeField, Tooltip("How bots notice other ships.")]
        private ShipSensor[] sensors = System.Array.Empty<ShipSensor>();

        [SerializeField, Tooltip("Seconds a bot remembers a ship after losing sight of it.")]
        private ByDifficulty<float> memorySeconds = new(12f);

        [SerializeField, Tooltip("Seconds a bot keeps carrying a lost ship along its last velocity (where it was heading).")]
        private ByDifficulty<float> guessAheadSeconds = new(1.5f);

        [SerializeField, Tooltip("Rough directions to ships a bot can't see, like a player's off-screen arrows; bots head along them to find the fight.")]
        private ShipBearingSettings bearings = new();

        [SerializeField, Tooltip("Difficulty per Bot Setup level: 0 Easy, 1 Normal, 2 Hard. Missing entries use the last one.")]
        private UtilityDifficulty[] difficulties = System.Array.Empty<UtilityDifficulty>();

        public override void Install(GameObject ship, BotRequest bot)
        {
            if (ship == null || coreBrain == null || profile == null)
            {
                Debug.LogError($"{name}: needs a ship, a core brain and a pilot profile to install a bot.", this);
                return;
            }

            UtilityAgent agent = GetOrAdd<UtilityAgent>(ship);
            ShipPerception perception = GetOrAdd<ShipPerception>(ship);
            perception.SetSensors(sensors);
            perception.SetMemory(memorySeconds, guessAheadSeconds);
            perception.SetBearings(bearings);
            GetOrAdd<ShipThreatMemory>(ship);
            GetOrAdd<MatchUrgencySource>(ship);
            AIShipPilot pilot = GetOrAdd<AIShipPilot>(ship);

            agent.Difficulty = DifficultyFor(bot.DifficultyLevel);
            agent.SetGraphs(coreBrain, bot.BrainLayer as UtilityGraphAsset);
            // Rebuild now that perception and the other optional components are on the ship.
            pilot.SetProfile(profile);

            if (ship.TryGetComponent(out ShipActivation activation))
                activation.AddControl(pilot);
        }

        private UtilityDifficulty DifficultyFor(int level)
        {
            if (difficulties.Length == 0)
                return null;
            return difficulties[Mathf.Clamp(level, 0, difficulties.Length - 1)];
        }

        private static T GetOrAdd<T>(GameObject ship) where T : Component
            => ship.TryGetComponent(out T existing) ? existing : ship.AddComponent<T>();
    }
}
