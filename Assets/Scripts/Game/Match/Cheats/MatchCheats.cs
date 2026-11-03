using CQC.Game.DebugMenu;
using extDebug.Menu;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.Match.Cheats
{
    /// <summary>
    /// Match cheats on the extDebug menu. Only compiled with <c>CQC_DEBUG_ALLOW_MATCH_CHEATS</c> and
    /// <c>EXT_DEBUG_ENABLE</c>. Each acts on the running match, and does nothing without one.
    /// </summary>
    [NoAutoStaticsCleanup]
    internal static class MatchCheats
    {
        // Kept across play sessions without a domain reload, so the old item can be swapped out instead of doubled.
        private static DMItem s_EndMatchItem;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Register()
        {
            s_EndMatchItem?.Parent?.Remove(s_EndMatchItem);
            s_EndMatchItem = DM.Add(DebugMenuPaths.EndMatchNow, _ =>
            {
                if (MatchRunner.TryGetInstance(out var runner))
                    runner.ForceEndMatch();
            });
        }
    }
}
