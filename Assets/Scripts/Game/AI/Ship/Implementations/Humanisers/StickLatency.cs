using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Reaction time on the move stick: the ship flies with the stick the pilot wanted a moment ago, so it starts
    /// turns and brakes late, like a person reacting to what they see.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Stick Latency", order = -820)]
    public sealed class StickLatency : ShipHumaniser<StickLatency.State>
    {
        /// <summary>Recent move sticks.</summary>
        public sealed class State
        {
            public readonly TimedHistory<Vector2> Sticks = new();
        }

        [Tooltip("The delay at the sloppiest (skill curve = 1), in seconds.")]
        [SerializeField, Range(0f, 1f)] private float maxLatencySeconds = 0.18f;

        [Tooltip("How much of the max delay each skill gets: 1 = all of it, 0 = instant.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve latencyBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            state.Sticks.Record(ctx.Time, controls.Move);

            float latency = maxLatencySeconds * latencyBySkill.Evaluate(ctx.Skill);
            controls.Move = state.Sticks.ValueAt(ctx.Time - latency);
        }
    }
}
