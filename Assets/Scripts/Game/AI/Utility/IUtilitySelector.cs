using System;

namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// Picks a brain's winning option from its final scores (momentum already applied). Returns -1 when nothing
    /// qualifies. Mark implementations <c>[Serializable]</c>.
    /// </summary>
    public interface IUtilitySelector
    {
        int Select(ReadOnlySpan<float> scores, float minimumScore, Random random);
    }
}
