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
        /// <summary>Skill used when an agent has no difficulty set.</summary>
        public const float DefaultSkill = 0.5f;

        [Tooltip("How good a pilot this is, 0 = clumsy beginner, 1 = flawless. Humanisers and filters scale with it.")]
        [SerializeField, Range(0f, 1f)] private float skill = DefaultSkill;

        /// <summary>0 = clumsy beginner, 1 = flawless.</summary>
        public float Skill => skill;

        /// <summary>The skill of <paramref name="difficulty"/>, or <see cref="DefaultSkill"/> when it is null.</summary>
        public static float SkillOf(UtilityDifficulty difficulty) =>
            difficulty != null ? difficulty.skill : DefaultSkill;
    }
}
