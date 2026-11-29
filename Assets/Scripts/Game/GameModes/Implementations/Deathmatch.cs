using System.Collections;
using CQC.Game.GameModes.Modes.Rules;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    [CreateAssetMenu(fileName = "New Deathmatch", menuName = EditorMenuLocation + "Deathmatch", order = -996)]
    [RequireMatchRule(typeof(TimeLimitRule))]
    [RequireMatchRule(typeof(KillLimitRule))]
    public class Deathmatch : AbstractGameModeImplementation
    {
        private TimeLimitRule m_TimeLimit;
        private KillLimitRule m_KillLimit;

        protected override IScoreboard CreateScoreboard() => new IntScoreboard();

        protected override Awaitable PrepareGameMode_Internal()
        {
            m_TimeLimit = GetRule<TimeLimitRule>();
            m_KillLimit = GetRule<KillLimitRule>();
            return Awaitable.NextFrameAsync(); // EndOfFrameAsync never completes in batchmode (no rendering).
        }

        protected override bool ShouldEndMatch_Internal()
            => m_TimeLimit is { IsExpired: true } || m_KillLimit is { IsReached: true };

        protected override void TickGameMode_Internal()
        {
        }
    }
}
