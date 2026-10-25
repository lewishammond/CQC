#if CQC_DEBUG_ALLOW_SHIP_DAMAGE && EXT_DEBUG_ENABLE

using System.Collections.Generic;
using extDebug.Menu;

namespace CQC.Game.Ship
{
    public sealed partial class ShipLifecycle
    {
        private const float DebugProtectionSeconds = 1.5f;

        private readonly List<DMItem> m_DebugItems = new();

        // Sits beside ShipHealth's Kill item, so a ship can be killed and brought back from the same branch.
        partial void RegisterDebugMenu()
        {
            if (health == null)
                return;
            string branch = $"Ship Damage/{health.transform.root.name} [{health.GetHashCode()}]/";
            m_DebugItems.Add(DM.Add(branch + "Respawn Here", _ =>
                Respawn(transform.position, transform.eulerAngles.z, DebugProtectionSeconds)));
        }

        partial void UnregisterDebugMenu()
        {
            foreach (DMItem item in m_DebugItems)
                item.Parent?.Remove(item);
            m_DebugItems.Clear();
        }
    }
}

#endif
