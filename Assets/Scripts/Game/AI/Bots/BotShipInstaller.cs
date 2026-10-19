using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.ShipSpawner;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>
    /// Turns a freshly spawned ship into a bot's ship (or registers a human's ship so bots can see it). Works on
    /// inactive ships, before they're switched on.
    /// </summary>
    public static class BotShipInstaller
    {
        /// <summary>
        /// Removes human input from <paramref name="ship"/> and puts a bot pilot in it, flying with
        /// <paramref name="profile"/>'s brain and skill.
        /// </summary>
        public static BotAgent InstallBot(GameObject ship, BotParticipant participant, BotDifficultyProfile profile)
        {
            var activation = ship.GetComponentInChildren<ShipActivation>(true);
            var controls = ship.GetComponentInChildren<ShipControls>(true);
            var host = controls != null ? controls.gameObject : ship;
            RemoveHumanControls(ship);

            RegisterShip(host, participant.Name, 0);
            if (!host.TryGetComponent(out BotAgent bot))
                bot = host.AddComponent<BotAgent>();
            if (!host.TryGetComponent(out BotShipControlSource _))
                host.AddComponent<BotShipControlSource>();
            if (profile != null)
                bot.Configure(profile.Brain, profile.Skill, profile.BrainOverrides);
            else
                Debug.LogWarning($"No difficulty profile for bot {participant}; it won't do anything.", ship);
            activation?.AddControl(bot);

            participant.Ship = ship;
            participant.Agent = bot;
            ship.name = $"{ship.name} [{participant.Name}]";
            return bot;
        }

        /// <summary>
        /// Takes the player's input off <paramref name="ship"/>, so something else (a bot, a script) can fly it. A ship's
        /// ShipInput listens to every gamepad until a player is assigned, so a ship nobody plays must never keep one.
        /// </summary>
        public static void RemoveHumanControls(GameObject ship)
        {
            var activation = ship.GetComponentInChildren<ShipActivation>(true);
            foreach (var source in ship.GetComponentsInChildren<PlayerShipControlSource>(true)) {
                activation?.RemoveControl(source);
                source.enabled = false;
                Object.Destroy(source);
            }
            foreach (var input in ship.GetComponentsInChildren<ShipInput>(true)) {
                activation?.RemoveControl(input);
                input.enabled = false;
                Object.Destroy(input);
            }
        }

        /// <summary>Makes <paramref name="ship"/> visible to bots (every ship in a match should be).</summary>
        public static AIAgent RegisterShip(GameObject ship, string displayName, int team)
        {
            var controls = ship.GetComponentInChildren<ShipControls>(true);
            var host = controls != null ? controls.gameObject : ship;
            if (!host.TryGetComponent(out AIAgent agent))
                agent = host.AddComponent<AIAgent>();
            agent.DisplayName = displayName;
            agent.Team = team;
            return agent;
        }

        /// <summary>
        /// The start spawner for bot slot <paramref name="slot"/>; if the level has none for that slot, any spawner no
        /// one else has used.
        /// </summary>
        public static IStartingSpawner PickSpawner(int slot, IEnumerable<IStartingSpawner> spawners, ICollection<IStartingSpawner> used)
        {
            IStartingSpawner fallback = null;
            foreach (var spawner in spawners) {
                if (used.Contains(spawner))
                    continue;
                if (spawner.IsStartingSpawnerForSlot(slot))
                    return spawner;
                fallback ??= spawner;
            }
            return fallback;
        }
    }
}
