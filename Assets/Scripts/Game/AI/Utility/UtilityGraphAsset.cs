using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// Compiled Utility AI graph: shared utilities plus the brains that choose between them. Produced by the
    /// <c>.utilityai</c> importer; immutable at runtime (per-agent state lives in <see cref="UtilityBrainSet"/>).
    /// </summary>
    public sealed class UtilityGraphAsset : ScriptableObject
    {
        [SerializeReference] private List<IUtility> utilities = new();
        [SerializeField] private List<BrainDefinition> brains = new();

        public IReadOnlyList<IUtility> Utilities => utilities;
        public IReadOnlyList<BrainDefinition> Brains => brains;

        /// <summary>Replaces the content. Used by the importer and by tests building graphs in code.</summary>
        public void SetContent(IEnumerable<IUtility> newUtilities, IEnumerable<BrainDefinition> newBrains)
        {
            utilities.Clear();
            brains.Clear();
            if (newUtilities != null)
                utilities.AddRange(newUtilities);
            if (newBrains != null)
                brains.AddRange(newBrains);
        }
    }
}
