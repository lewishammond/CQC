#if CQC_SIM_HARNESS
using System;
using Game.Player;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.MatchSpawning
{
    /// <summary>
    /// Dev-only (CQC_SIM_HARNESS): lets the simulation harness hand player ships to bot pilots, so a match can run with
    /// nobody at the controls while the split screen, HUD and results still work. Never set outside the harness.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SimSpawnHooks
    {
        /// <summary>Returns the bot that flies <c>player</c>'s ship, or null to leave it to the player.</summary>
        public static Func<IPlayer, BotRequest?> PlayerAutopilot;
    }
}
#endif
