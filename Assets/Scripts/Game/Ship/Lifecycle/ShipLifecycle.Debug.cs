#if CQC_DEBUG_ALLOW_SHIP_DAMAGE && EXT_DEBUG_ENABLE

using System.Collections.Generic;
using CQC.Game.DebugMenu;
using extDebug.Menu;

namespace CQC.Game.Ship
{
    public sealed partial class ShipLifecycle
    {
        private const float DebugProtectionSeconds = 1.5f;

        private readonly List<DMItem> m_DebugItems = new();

        // Same ship branch as ShipHealth, under Lifecycle/: kill a ship there, then bring it back from the same place.
        partial void RegisterDebugMenu()
        {
            if (health == null)
                return;
            string branch = DebugMenuPaths.ShipBranch(health.transform.root.name, health.GetHashCode());
            m_DebugItems.Add(DM.Add(branch + DebugMenuPaths.ShipLifecycle + "Respawn Here", _ =>
                Respawn(transform.position, transform.eulerAngles.z, DebugProtectionSeconds)));
        }

        partial void UnregisterDebugMenu()
        {
            foreach (DMItem item in m_DebugItems)
                ShipHealth.RemoveAndPrune(item);
            m_DebugItems.Clear();
        }
    }
}

#endif
