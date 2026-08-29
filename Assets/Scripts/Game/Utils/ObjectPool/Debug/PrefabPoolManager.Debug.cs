#if CQC_DEBUG_OBJECTPOOLS
using extDebug.Menu;

namespace Game.Utils.ObjectPools
{
    public partial class PrefabPoolManager
    {
        private bool m_DebuggerRegistered;

        private void RegisterDebugger()
        {
            if (m_DebuggerRegistered)
                return;

            DM.Add("Object Pools", () => m_Pools.Values, BuildPoolDebugMenu, pool => pool.DisplayName);
            m_DebuggerRegistered = true;
        }

        private static void BuildPoolDebugMenu(DMBranch branch, GameObjectPool pool)
        {
            branch.Add("Current Use", () => pool.CurrentUseCount);
            branch.Add("Maximum Use", () => pool.MaxUseCount);
            branch.Add("Capacity", () => pool.MaxCapacity);
            branch.Add("Current Use Rate", () => pool.CurrentUseRate).SetPrecision(2);
            branch.Add("Maximum Use Rate", () => pool.MaxUseRate).SetPrecision(2);
        }
    }
}
#endif
