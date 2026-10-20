using UnityEngine;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// What a winning utility asks the agent to do (Flee, Strafe, Fire…). Utilities only score; game code maps the
    /// winning action to behaviour by reference (<c>decision.Action == flee</c>), so several utilities can share one
    /// action and neither side knows about the other.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Utility Action Id", fileName = "ActionId")]
    public sealed class UtilityActionId : ScriptableObject
    {
    }
}
