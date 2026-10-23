using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor.Curves
{
    /// <summary>
    /// The raw value each Value node read on the agent being watched, so curve charts can mark "now". The live debugger
    /// fills it while it paints a graph; nothing is stored when no agent is watched.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only; cleared whenever the debugger stops watching.
    public static class ResponseCurveLiveValues
    {
        private static readonly Dictionary<Hash128, float> s_Raw = new();

        public static void Report(Hash128 nodeId, float raw) => s_Raw[nodeId] = raw;

        public static void Clear() => s_Raw.Clear();

        public static float? Get(Hash128 nodeId) => s_Raw.TryGetValue(nodeId, out float raw) ? raw : (float?)null;
    }
}
