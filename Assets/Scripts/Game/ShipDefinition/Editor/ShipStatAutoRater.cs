using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;

namespace CQC.Game.ShipDefinition.Editor
{
    /// <summary>
    /// Re-rates ship stats automatically whenever a ship is added to or removed from a ShipDatabase,
    /// or a ship definition, prefab or any profile it uses is saved, imported or deleted. No button needed.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only debounce state.
    internal sealed class ShipStatAutoRater : AssetPostprocessor
    {
        private static readonly List<string> pendingPaths = new();
        private static bool queued;
        private static bool forceRate;

        private static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom, bool didDomainReload)
        {
            var any = false;
            foreach (var path in imported) {
                if (IsCandidate(path)) {
                    pendingPaths.Add(path);
                    any = true;
                }
            }
            foreach (var path in deleted) {
                // A removed ship or profile changes everyone's relative rating.
                if (IsCandidate(path)) {
                    forceRate = true;
                    any = true;
                }
            }

            if (!any || queued)
                return;

            queued = true;
            EditorApplication.delayCall += Flush;
        }

        private static void Flush()
        {
            queued = false;
            var rate = forceRate || IsRelevant(pendingPaths);
            forceRate = false;
            pendingPaths.Clear();
            if (rate)
                ShipStatRater.RateAll();
        }

        private static bool IsCandidate(string path) => path.EndsWith(".asset") || path.EndsWith(".prefab");

        private static bool IsRelevant(List<string> paths)
        {
            var deps = ShipStatRater.DependencyPaths();
            foreach (var path in paths) {
                if (deps.Contains(path) || AssetDatabase.GetMainAssetTypeAtPath(path) == typeof(ShipDatabase))
                    return true;
            }
            return false;
        }
    }
}
