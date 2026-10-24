using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// An unsteady hand: while the stick is held, its direction drifts slowly either side of where it should be and
    /// the push eases off now and then, so the ship never flies a perfectly straight line.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Stick Wander", order = -818)]
    public sealed class StickWander : ShipHumaniser<StickWander.State>
    {
        /// <summary>This pilot's own wobble pattern, picked once so every ship wanders differently.</summary>
        public sealed class State
        {
            public bool Picked;
            public float SlowWaveSpeed, SlowWaveOffset;
            public float FastWaveSpeed, FastWaveOffset;
        }

        [Tooltip("How far the direction drifts at the sloppiest, in degrees either side.")]
        [SerializeField, Range(0f, 45f)] private float maxDriftDegrees = 12f;

        [Tooltip("How much of the push is lost at worst at the sloppiest (0..1).")]
        [SerializeField, Range(0f, 1f)] private float maxPushLoss = 0.25f;

        [Tooltip("How fast the drift wobbles, in waves per second.")]
        [SerializeField, Range(0.05f, 3f)] private float wobblesPerSecond = 0.6f;

        [Tooltip("How unsteady each skill is: 1 = the full drift above, 0 = rock steady.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve unsteadinessBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            if (!state.Picked)
                PickPattern(in ctx, state);

            float unsteadiness = unsteadinessBySkill.Evaluate(ctx.Skill);
            if (SkillCurve.IsOff(unsteadiness) || Steering.IsZero(controls.Move))
                return;

            // Two sine waves at unrelated speeds add up to a wobble that doesn't visibly repeat. Range -1..1.
            float slow = Mathf.Sin(ctx.Time * state.SlowWaveSpeed + state.SlowWaveOffset);
            float fast = Mathf.Sin(ctx.Time * state.FastWaveSpeed + state.FastWaveOffset);
            float wobble = slow * 0.65f + fast * 0.35f;

            float drift = wobble * maxDriftDegrees * unsteadiness;
            float pushLoss = (fast * 0.5f + 0.5f) * maxPushLoss * unsteadiness;

            controls.Move = Steering.Rotate(controls.Move, drift) * (1f - pushLoss);
        }

        private void PickPattern(in ShipPilotContext ctx, State state)
        {
            float radiansPerSecond = wobblesPerSecond * 2f * Mathf.PI;
            state.SlowWaveSpeed = radiansPerSecond * ctx.Random.Range(0.7f, 1.3f);
            state.FastWaveSpeed = radiansPerSecond * ctx.Random.Range(2.1f, 2.9f);
            state.SlowWaveOffset = ctx.Random.Range(0f, 2f * Mathf.PI);
            state.FastWaveOffset = ctx.Random.Range(0f, 2f * Mathf.PI);
            state.Picked = true;
        }
    }
}
