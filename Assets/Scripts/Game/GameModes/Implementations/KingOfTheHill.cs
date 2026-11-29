using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Levels;
using CQC.Game.Props.Hill;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    /// <summary>
    /// Hold the hill alone to score: one point per second (<see cref="ScoreOnHold"/>), nobody scores while rivals share
    /// it, and a kill in or of a ship in the hill earns a bonus (<see cref="ScoreOnKillInHill"/>). The level's Objective Zone markers become hills (<see cref="HillSpawner"/>); <see cref="HillSelectionRule"/>
    /// picks which one is live and when it moves. The match ends on the time or hold limit. The same class runs Solo and
    /// Teams: the Teams asset adds <see cref="TeamsRequired"/>, so ships score for their team.
    /// </summary>
    [CreateAssetMenu(fileName = "New King Of The Hill", menuName = EditorMenuLocation + "King Of The Hill", order = -994)]
    [RequireMatchRule(typeof(TimeLimitRule))]
    [RequireMatchRule(typeof(HoldLimitRule))]
    [RequireMatchRule(typeof(ScoreOnHold))]
    [RequireMatchRule(typeof(ScoreOnKillInHill))]
    [RequireMatchRule(typeof(HillSelectionRule))]
    [RequireMatchRule(typeof(RespawnTimeRule))]
    public class KingOfTheHill : AbstractGameModeImplementation
    {
        [SerializeField, Tooltip("The hill spawned at each of the level's Objective Zone markers.")]
        private HillZone hillPrefab;

        private TimeLimitRule m_TimeLimit;
        private HoldLimitRule m_HoldLimit;

        protected override IScoreboard CreateScoreboard() => new FloatScoreboard();

        protected override Awaitable PrepareGameMode_Internal()
        {
            m_TimeLimit = GetRule<TimeLimitRule>();
            m_HoldLimit = GetRule<HoldLimitRule>();

            if (HillSpawner.SpawnFromMarkers(LevelRoot.Current, hillPrefab) == 0 && HillZone.All.Count == 0)
                Debug.LogWarning($"{name}: the level has no Objective Zone markers, so there is no hill to hold.", this);

            return Awaitable.NextFrameAsync(); // EndOfFrameAsync never completes in batchmode (no rendering).
        }

        protected override bool ShouldEndMatch_Internal()
            => m_TimeLimit is { IsExpired: true } || m_HoldLimit is { IsReached: true };

        protected override void TickGameMode_Internal()
        {
        }
    }
}
