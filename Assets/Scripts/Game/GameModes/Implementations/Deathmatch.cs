using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    [CreateAssetMenu(fileName = "New Deathmatch", menuName = EditorMenuLocation + "Deathmatch", order = 2001)]
    [RequireMatchRule(typeof(TimeLimitRule))]
    [RequireMatchRule(typeof(KillLimitRule))]
    public class Deathmatch : AbstractGameModeImplementation
    {
        private TimeLimitRule m_TimeLimit;

        protected override IScoreboard CreateScoreboard() => new IntScoreboard();

        protected override Awaitable PrepareGameMode_Internal()
        {
            m_TimeLimit = GetRule<TimeLimitRule>();
            return Awaitable.EndOfFrameAsync();
        }

        protected override bool ShouldEndMatch_Internal() => m_TimeLimit != null && m_TimeLimit.IsExpired;

        protected override void TickGameMode_Internal()
        {
        }
    }
}
