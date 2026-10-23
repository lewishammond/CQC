using System.Collections.Generic;
using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// Lists what a utility is scored against, e.g. every enemy ship. Wired into a Utility's For Each port, the utility
    /// is scored once per target (Value and Precondition nodes read <see cref="IUtilityBrain.Target"/>) and the best
    /// target wins along with it. <paramref name="targets"/> arrives empty; fill it without allocating.
    /// </summary>
    public interface IUtilityTargetSource
    {
        void GetTargets(IUtilityBrain brain, List<UnityEngine.Object> targets);
    }
}
