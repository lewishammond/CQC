#if CQC_DEBUG_OBJECTPOOLS && EXT_DEBUG_ENABLE
using CQC.Game.DebugMenu;
using extDebug.Menu;

namespace CQC.Game.Utils.ObjectPools
{
    public partial class PrefabPoolManager
    {
        private bool m_DebuggerRegistered;

        private void RegisterDebugger()
        {
            if (m_DebuggerRegistered)
                return;

            DM.Add(DebugMenuPaths.ObjectPools, () => m_Pools.Values, BuildPoolDebugMenu, pool => pool.DisplayName);
            m_DebuggerRegistered = true;
        }

        private static void BuildPoolDebugMenu(DMBranch branch, GameObjectPool pool)
        {
            // Dynamic branches only repaint when explicitly requested. Keep the active pool view live.
            branch.AutoRepaint = 0.1f;
            branch.Add("Current Use", () => pool.CurrentUseCount);
            branch.Add("Maximum Use", () => pool.MaxUseCount);
            branch.Add("Capacity", () => pool.MaxCapacity);
            branch.Add("Current Use Rate", () => pool.CurrentUseRate).SetPrecision(2);
            branch.Add("Maximum Use Rate", () => pool.MaxUseRate).SetPrecision(2);
        }
    }
}
#endif
