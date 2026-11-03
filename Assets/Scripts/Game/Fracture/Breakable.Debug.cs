#if CQC_DEBUG_ALLOW_BREAKABLE_DEBUG && EXT_DEBUG_ENABLE

using System;
using CQC.Game.DebugMenu;
using extDebug.Menu;

namespace CQC.Game.Fracture
{
    public partial class BreakableObject
    {
        private DMAction m_Action;
        
        private void OnEnable()
        {
            m_Action=   DM.Add($"{DebugMenuPaths.Breakables}{gameObject.name}", _ => TryBreak());
        }

        private void OnDisable()
        {
            m_Action.Order = int.MaxValue;
            m_Action.SetEnabled(false);
        }
    }
}

#endif