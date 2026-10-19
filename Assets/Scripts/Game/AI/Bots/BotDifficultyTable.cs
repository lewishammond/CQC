using CQC.Game.Loading;
using UnityEngine;

namespace CQC.Game.AI.Bots
{
    /// <summary>Which <see cref="BotDifficultyProfile"/> each difficulty on the Bot Setup screen uses.</summary>
    [CreateAssetMenu(fileName = "BotDifficultyTable", menuName = "CQC/AI/Bot Difficulty Table", order = 303)]
    public sealed class BotDifficultyTable : ScriptableObject
    {
        [SerializeField] private BotDifficultyProfile easy;
        [SerializeField] private BotDifficultyProfile normal;
        [SerializeField] private BotDifficultyProfile hard;

        /// <summary>The profile for <paramref name="difficulty"/>, falling back to Normal, then any set.</summary>
        public BotDifficultyProfile Get(BotDifficulty difficulty)
        {
            var profile = difficulty switch {
                BotDifficulty.Easy => easy,
                BotDifficulty.Hard => hard,
                _ => normal,
            };
            return profile != null ? profile : normal != null ? normal : easy != null ? easy : hard;
        }

        public void Set(BotDifficultyProfile easyProfile, BotDifficultyProfile normalProfile, BotDifficultyProfile hardProfile)
        {
            easy = easyProfile;
            normal = normalProfile;
            hard = hardProfile;
        }
    }
}
