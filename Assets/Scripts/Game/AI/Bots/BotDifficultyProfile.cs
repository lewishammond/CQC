using System.Collections.Generic;
using CQC.Game.Loading;
using CQC.Game.ShipDefinition;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>
    /// Everything that makes a bot Easy, Normal or Hard: which ship it flies, which brain it thinks with, how good its
    /// senses and aim are, and any brain variables to change (e.g. a braver "Flee Health" on Hard).
    /// </summary>
    [CreateAssetMenu(fileName = "BotDifficulty", menuName = "CQC/AI/Bot Difficulty Profile", order = 302)]
    public sealed class BotDifficultyProfile : ScriptableObject
    {
        public enum ShipChoice
        {
            /// <summary>Each bot gets a random ship from the list.</summary>
            Random,
            /// <summary>Bots take the ships in order (bot 1 the first, bot 2 the second…), wrapping around.</summary>
            InOrder,
        }

        [Tooltip("Ships bots of this difficulty fly. Empty = the same ship as player 1.")]
        [SerializeField] private List<ShipDefinition.ShipDefinition> ships = new();
        [Tooltip("How each bot picks from the ships above.")]
        [SerializeField] private ShipChoice shipChoice = ShipChoice.Random;
        [Tooltip("What bots of this difficulty decide to do (a .botbrain graph).")]
        [SerializeField] private BotBrain brain;
        [Tooltip("How well they see, react, aim and shoot.")]
        [SerializeField] private BotSkill skill = BotSkill.Normal;
        [Tooltip("Brain variables to change for this difficulty, by name. Variables not listed keep the graph's value.")]
        [SerializeField] private List<BrainParameterOverride> brainOverrides = new();

        public BotBrain Brain => brain;
        public BotSkill Skill => skill;
        public IReadOnlyList<BrainParameterOverride> BrainOverrides => brainOverrides;
        public IReadOnlyList<ShipDefinition.ShipDefinition> Ships => ships;

        /// <summary>The ship for the <paramref name="botIndex"/>th bot (0-based), or <paramref name="fallback"/> when none are listed.</summary>
        public IShipDefinition PickShip(int botIndex, IShipDefinition fallback)
        {
            int count = 0;
            foreach (var ship in ships) {
                if (ship != null)
                    count++;
            }
            if (count == 0)
                return fallback;

            int pick = shipChoice == ShipChoice.InOrder ? botIndex % count : UnityEngine.Random.Range(0, count);
            foreach (var ship in ships) {
                if (ship == null)
                    continue;
                if (pick-- == 0)
                    return ship;
            }
            return fallback;
        }

        /// <summary>Sets everything at once (tests and tools).</summary>
        public void Set(BotBrain newBrain, BotSkill newSkill, IEnumerable<BrainParameterOverride> overrides = null)
        {
            brain = newBrain;
            skill = newSkill;
            brainOverrides.Clear();
            if (overrides != null)
                brainOverrides.AddRange(overrides);
        }
    }
}
