using UnityEngine;

namespace CQC.Game.AI.Utility.Difficulty
{
    /// <summary>
    /// A difficulty level (Easy, Normal, Hard…). Agents run the graph at one difficulty; By Difficulty nodes in the graph
    /// pick a value per difficulty. Shared across graphs so lookups survive renames.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Utility Difficulty", order = -839, fileName = "Difficulty")]
    public sealed class UtilityDifficulty : ScriptableObject
    {
    }
}
