using System.Collections.Generic;
using CQC.Game.AI.Utility.Difficulty;

namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>
    /// Merges a core graph with an optional mode layer (e.g. Capture the Flag). The layer's utilities are appended
    /// after the core's. Brains merge by <see cref="UtilityBrainId"/>: the core brain keeps its settings and gains (or,
    /// with <see cref="BrainMergeMode.Replace"/>, swaps to) the layer's options. Layer-only brains are added whole.
    /// Runs once when an agent builds or changes difficulty, never per tick.
    /// </summary>
    public static class UtilityGraphLayering
    {
        public static void Merge(UtilityGraphAsset core, UtilityGraphAsset layer, UtilityDifficulty difficulty,
            List<Utility> utilities, List<BrainDefinition> brains, List<UtilityGraphAsset> utilitySources = null)
        {
            utilities.Clear();
            brains.Clear();
            utilitySources?.Clear();

            IReadOnlyList<Utility> coreUtilities = core.GetUtilities(difficulty);
            utilities.AddRange(coreUtilities);
            AddSources(utilitySources, core, coreUtilities.Count);
            brains.AddRange(core.GetBrains(difficulty));
            if (layer == null || layer == core)
                return;

            int offset = utilities.Count;
            IReadOnlyList<Utility> layerUtilities = layer.GetUtilities(difficulty);
            utilities.AddRange(layerUtilities);
            AddSources(utilitySources, layer, layerUtilities.Count);

            var options = new List<int>();
            foreach (BrainDefinition layerBrain in layer.GetBrains(difficulty))
            {
                if (layerBrain == null)
                    continue;
                int index = IndexOf(brains, layerBrain.Id);
                options.Clear();
                if (index >= 0 && layerBrain.LayerMerge == BrainMergeMode.Add)
                    options.AddRange(brains[index].Options);
                foreach (int option in layerBrain.Options)
                    options.Add(option + offset);

                if (index >= 0)
                    brains[index] = brains[index].WithOptions(options);
                else
                    brains.Add(layerBrain.WithOptions(options));
            }
        }

        private static void AddSources(List<UtilityGraphAsset> sources, UtilityGraphAsset graph, int count)
        {
            if (sources == null)
                return;
            for (int i = 0; i < count; i++)
                sources.Add(graph);
        }

        private static int IndexOf(List<BrainDefinition> brains, UtilityBrainId id)
        {
            for (int i = 0; i < brains.Count; i++)
            {
                if (brains[i] != null && brains[i].Id == id)
                    return i;
            }
            return -1;
        }
    }
}
