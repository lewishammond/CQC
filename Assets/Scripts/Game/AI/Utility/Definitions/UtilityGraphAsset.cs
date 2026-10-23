using System;
using System.Collections.Generic;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;

namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>
    /// Compiled Utility AI graph: shared utilities plus the brains that choose between them. Produced by the
    /// <c>.utilityai</c> importer; immutable at runtime (per-agent state lives in <see cref="UtilityBrainSet"/>).
    /// </summary>
    public sealed class UtilityGraphAsset : ScriptableObject
    {
        [SerializeReference] private List<Utility> utilities = new();
        [SerializeField] private List<BrainDefinition> brains = new();
        [SerializeField] private List<DifficultyVariant> difficulties = new();

        /// <summary>The graph with every By Difficulty node at Default.</summary>
        public IReadOnlyList<Utility> Utilities => utilities;
        public IReadOnlyList<BrainDefinition> Brains => brains;

        /// <summary>The graph compiled for <paramref name="difficulty"/>; the Default copy if no node overrides it.</summary>
        public IReadOnlyList<Utility> GetUtilities(UtilityDifficulty difficulty) => Find(difficulty)?.Utilities ?? utilities;

        /// <inheritdoc cref="GetUtilities"/>
        public IReadOnlyList<BrainDefinition> GetBrains(UtilityDifficulty difficulty) => Find(difficulty)?.Brains ?? brains;

        /// <summary>
        /// Adds the graph compiled for one difficulty. Same utilities and brains in the same order as the Default copy;
        /// only settings differ.
        /// </summary>
        public void AddDifficulty(UtilityDifficulty difficulty, IEnumerable<Utility> newUtilities, IEnumerable<BrainDefinition> newBrains)
        {
            if (difficulty == null || Find(difficulty) != null)
                return;
            var variant = new DifficultyVariant { Difficulty = difficulty };
            variant.Utilities.AddRange(newUtilities);
            variant.Brains.AddRange(newBrains);
            difficulties.Add(variant);
        }

        private DifficultyVariant Find(UtilityDifficulty difficulty)
        {
            if (difficulty == null)
                return null;
            foreach (DifficultyVariant variant in difficulties)
            {
                if (variant.Difficulty == difficulty)
                    return variant;
            }
            return null;
        }

        /// <summary>Replaces the content. Used by the importer and by tests building graphs in code.</summary>
        public void SetContent(IEnumerable<Utility> newUtilities, IEnumerable<BrainDefinition> newBrains)
        {
            utilities.Clear();
            brains.Clear();
            difficulties.Clear();
            if (newUtilities != null)
                utilities.AddRange(newUtilities);
            if (newBrains != null)
                brains.AddRange(newBrains);
        }

        [Serializable]
        private sealed class DifficultyVariant
        {
            public UtilityDifficulty Difficulty;
            [SerializeReference] public List<Utility> Utilities = new();
            public List<BrainDefinition> Brains = new();
        }
    }
}
