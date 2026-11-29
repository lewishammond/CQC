using CQC.Game.GameModes.Modes.Rules;
using CQC.Game.Levels;
using CQC.Game.Props.CTF;
using UnityEngine;

namespace CQC.Game.GameModes.Implementations
{
    /// <summary>
    /// Two teams, two flags. A team scores by carrying the enemy flag into its own base while its own flag is home.
    /// The level's Flag Base markers become the bases (<see cref="FlagBaseSpawner"/>); <see cref="FlagSpawnTimingRule"/>
    /// times the flags and <see cref="ScoreOnCapture"/> scores them. The match ends on the time or capture limit.
    /// </summary>
    [CreateAssetMenu(fileName = "New Capture The Flag", menuName = EditorMenuLocation + "Capture The Flag", order = -995)]
    [RequireMatchRule(typeof(TimeLimitRule))]
    [RequireMatchRule(typeof(CaptureLimitRule))]
    [RequireMatchRule(typeof(ScoreOnCapture))]
    [RequireMatchRule(typeof(FlagSpawnTimingRule))]
    [RequireMatchRule(typeof(TeamsRequired))]
    [RequireMatchRule(typeof(RespawnTimeRule))]
    public class CaptureTheFlag : AbstractGameModeImplementation
    {
        [SerializeField, Tooltip("The base spawned at each of the level's Flag Base markers. It spawns its team's flag.")]
        private FlagBase flagBasePrefab;

        private TimeLimitRule m_TimeLimit;
        private CaptureLimitRule m_CaptureLimit;

        protected override IScoreboard CreateScoreboard() => new IntScoreboard();

        protected override Awaitable PrepareGameMode_Internal()
        {
            m_TimeLimit = GetRule<TimeLimitRule>();
            m_CaptureLimit = GetRule<CaptureLimitRule>();

            if (FlagBaseSpawner.SpawnFromMarkers(LevelRoot.Current, flagBasePrefab) == 0 && FlagBase.All.Count == 0)
                Debug.LogWarning($"{name}: the level has no Flag Base markers, so there are no flags to capture.", this);

            return Awaitable.NextFrameAsync(); // EndOfFrameAsync never completes in batchmode (no rendering).
        }

        protected override bool ShouldEndMatch_Internal()
            => m_TimeLimit is { IsExpired: true } || m_CaptureLimit is { IsReached: true };

        protected override void TickGameMode_Internal()
        {
        }
    }
}
