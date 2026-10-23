using UnityEngine;

namespace CQC.Game.AI.Utility.Definitions
{
    /// <summary>Identity of a decision layer (Movement, Shoot, Plan…). Shared across graphs so lookups survive renames.</summary>
    [CreateAssetMenu(menuName = "CQC/AI/Utility Brain Id", fileName = "BrainId")]
    public sealed class UtilityBrainId : ScriptableObject
    {
    }
}
