using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// An unsteady aiming hand: the aim drifts slowly either side of where it should be, so a sloppy pilot's shots
    /// scatter round the target. Fine tracking near the nose wobbles less than a big swing.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Aim Wander", order = -815)]
    public sealed class AimWander : ShipHumaniser<AimWander.State>
    {
        /// <summary>This pilot's own wobble pattern, picked once so every ship wanders differently.</summary>
        public sealed class State
        {
            public bool Picked;
            public float SlowWaveSpeed, SlowWaveOffset;
            public float FastWaveSpeed, FastWaveOffset;
        }

        [Tooltip("How far the aim drifts at the sloppiest, in degrees either side.")]
        [SerializeField, Range(0f, 30f)] private float maxDriftDegrees = 8f;

        [Tooltip("Share of the drift left while the aim is close to the nose (fine tracking). 1 = no steadier.")]
        [SerializeField, Range(0f, 1f)] private float trackingSteadiness = 0.6f;

        [Tooltip("Degrees between nose and aim beyond which it counts as a swing, not fine tracking.")]
        [SerializeField, Range(1f, 90f)] private float swingDegrees = 20f;

        [Tooltip("How fast the drift wobbles, in waves per second.")]
        [SerializeField, Range(0.05f, 5f)] private float wobblesPerSecond = 0.9f;

        [Tooltip("How unsteady each skill is: 1 = the full drift above, 0 = rock steady.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve unsteadinessBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            if (!state.Picked)
                PickPattern(in ctx, state);

            float unsteadiness = unsteadinessBySkill.Evaluate(ctx.Skill);
            if (SkillCurve.IsOff(unsteadiness) || Steering.IsZero(controls.Aim))
                return;

            // Two sine waves at unrelated speeds add up to a wobble that doesn't visibly repeat. Range -1..1.
            float slow = Mathf.Sin(ctx.Time * state.SlowWaveSpeed + state.SlowWaveOffset);
            float fast = Mathf.Sin(ctx.Time * state.FastWaveSpeed + state.FastWaveOffset);
            float wobble = slow * 0.7f + fast * 0.3f;

            float swing = Mathf.Clamp01(Vector2.Angle(ctx.Self.Forward, controls.Aim) / swingDegrees);
            float share = Mathf.Lerp(trackingSteadiness, 1f, swing);

            controls.Aim = Steering.Rotate(controls.Aim, wobble * maxDriftDegrees * unsteadiness * share);
        }

        private void PickPattern(in ShipPilotContext ctx, State state)
        {
            float radiansPerSecond = wobblesPerSecond * 2f * Mathf.PI;
            state.SlowWaveSpeed = radiansPerSecond * ctx.Random.Range(0.7f, 1.3f);
            state.FastWaveSpeed = radiansPerSecond * ctx.Random.Range(2.3f, 3.1f);
            state.SlowWaveOffset = ctx.Random.Range(0f, 2f * Mathf.PI);
            state.FastWaveOffset = ctx.Random.Range(0f, 2f * Mathf.PI);
            state.Picked = true;
        }
    }
}
