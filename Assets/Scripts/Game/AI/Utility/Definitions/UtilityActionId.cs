using UnityEngine;

namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>
    /// What a winning utility asks the agent to do (Flee, Strafe, Fire…). Utilities only score; game code maps the
    /// winning action to behaviour by reference (<c>decision.Action == flee</c>), so several utilities can share one
    /// action and neither side knows about the other. Not sealed: subclasses (e.g. ship behaviours) carry the behaviour
    /// itself, so the asset picked on the Action port is also what runs.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Utility Action Id", order = -837, fileName = "ActionId")]
    public class UtilityActionId : ScriptableObject
    {
    }
}
