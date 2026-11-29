using System.Collections.Generic;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Nodes;
using CQC.Game.AI.Utility.Scoring;
using NUnit.Framework;
using UnityEditor;

namespace CQC.Game.AI.Utility.Tests
{
    /// <summary>
    /// Catches a stale or broken graph import: a Score Operation with no inputs always scores 0, so its option never wins
    /// (e.g. bots that never fire after an upgrade). Fix by reimporting the graph, or wiring the operation.
    /// </summary>
    public sealed class UtilityGraphIntegrityTests
    {
        [Test]
        public void EveryUtility_HasNonEmptyScoreOperations()
        {
            var difficulties = new List<UtilityDifficulty> { null };
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(UtilityDifficulty), new[] { "Assets" }))
                difficulties.Add(AssetDatabase.LoadAssetAtPath<UtilityDifficulty>(AssetDatabase.GUIDToAssetPath(guid)));

            var problems = new List<string>();
            var graphCount = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:" + nameof(UtilityGraphAsset), new[] { "Assets" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                foreach (UnityEngine.Object asset in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (!(asset is UtilityGraphAsset graph))
                        continue;
                    graphCount++;
                    foreach (UtilityDifficulty difficulty in difficulties)
                    {
                        foreach (Utility utility in graph.GetUtilities(difficulty))
                        {
                            if (utility != null && HasEmptyOperation(utility.Inputs))
                                problems.Add($"{path}: '{utility.Name}' ({(difficulty != null ? difficulty.name : "Default")})");
                        }
                    }
                }
            }

            Assert.Greater(graphCount, 0, "No Utility AI graphs found.");
            Assert.IsEmpty(problems, "Empty Score Operation (always scores 0). Reimport the graph:\n" + string.Join("\n", problems));
        }

        private static bool HasEmptyOperation(IReadOnlyList<UtilityInput> inputs)
        {
            if (inputs == null)
                return false;
            foreach (UtilityInput input in inputs)
            {
                if (input?.Provider is ScoreOperation operation && (operation.Inputs.Count == 0 || HasEmptyOperation(operation.Inputs)))
                    return true;
            }
            return false;
        }
    }
}
