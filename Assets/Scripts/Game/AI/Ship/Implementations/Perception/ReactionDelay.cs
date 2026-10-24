using CQC.Game.AI.Utility.Curves;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// The pilot sees its target as it was a moment ago, so it reacts late to the target turning or braking. Sloppier
    /// pilots see further into the past.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Perception/Reaction Delay", order = -816)]
    public sealed class ReactionDelay : ShipPerceptionFilter<ReactionDelay.State>
    {
        /// <summary>Recent snapshots of this channel's target.</summary>
        public sealed class State
        {
            public readonly TimedHistory<ShipSnapshot> Snapshots = new();
        }

        [Tooltip("The delay at the sloppiest (skill curve = 1), in seconds.")]
        [SerializeField, Range(0f, 1f)] private float maxDelaySeconds = 0.25f;

        [Tooltip("How much of the max delay each skill gets: 1 = all of it, 0 = sees the present.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve delayBySkill = SkillCurve.Falling();

        protected override void OnTargetChanged(in ShipPilotContext ctx, State state) => state.Snapshots.Clear();

        protected override void Perceive(in ShipPilotContext ctx, State state, in ShipSnapshot truth,
            ref ShipSnapshot perceived)
        {
            state.Snapshots.Record(ctx.Time, in perceived);

            float delay = maxDelaySeconds * delayBySkill.Evaluate(ctx.Skill);
            perceived = state.Snapshots.ValueAt(ctx.Time - delay, perceived);
        }
    }
}
