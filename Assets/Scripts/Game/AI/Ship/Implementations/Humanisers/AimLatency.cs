using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Reaction time on the aim stick: the nose follows where the pilot wanted to point a moment ago, so it is late
    /// onto a target that jinks and late to swing round to a new heading.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Aim Latency", order = -816)]
    public sealed class AimLatency : ShipHumaniser<AimLatency.State>
    {
        /// <summary>Recent aim sticks.</summary>
        public sealed class State
        {
            public readonly TimedHistory<Vector2> Aims = new();
        }

        [Tooltip("The delay at the sloppiest (skill curve = 1), in seconds.")]
        [SerializeField, Range(0f, 1f)] private float maxLatencySeconds = 0.25f;

        [Tooltip("How much of the max delay each skill gets: 1 = all of it, 0 = instant.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve latencyBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            state.Aims.Record(ctx.Time, controls.Aim);

            float latency = maxLatencySeconds * latencyBySkill.Evaluate(ctx.Skill);
            controls.Aim = state.Aims.ValueAt(ctx.Time - latency, controls.Aim);
        }
    }
}
