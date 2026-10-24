using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// A thumb on a real stick: it doesn't jump to the new position, it swings there and overshoots a little before
    /// settling. Sloppier pilots swing slower and overshoot more, so corrections come late and brakes run long.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Stick Spring", order = -819)]
    public sealed class StickSpring : ShipHumaniser<StickSpring.State>
    {
        /// <summary>Where the simulated thumb is and how fast it's moving.</summary>
        public sealed class State
        {
            public Vector2 Stick;
            public Vector2 StickVelocity;
        }

        [Tooltip("How quickly the stick follows at the sloppiest, in swings per second (Hz).")]
        [SerializeField, Range(0.5f, 10f)] private float sloppiestFrequency = 1.8f;

        [Tooltip("How quickly the stick follows at the tidiest, in swings per second (Hz).")]
        [SerializeField, Range(0.5f, 20f)] private float tidiestFrequency = 8f;

        [Tooltip("Damping at the sloppiest: 1 = no overshoot, lower = more overshoot and wobble.")]
        [SerializeField, Range(0.1f, 1f)] private float sloppiestDamping = 0.45f;

        [Tooltip("How sloppy each skill is: 1 = the sloppiest settings above, 0 = no spring at all.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve sloppinessBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            Vector2 wanted = controls.Move;
            float sloppiness = sloppinessBySkill.Evaluate(ctx.Skill);

            if (SkillCurve.IsOff(sloppiness))
            {
                // Perfect pilot: no spring. Keep the state in step so turning sloppiness up later doesn't jolt.
                state.Stick = wanted;
                state.StickVelocity = Vector2.zero;
                return;
            }

            // A damped spring pulling the thumb toward the wanted stick:
            // acceleration = ω² · (wanted − stick) − 2ζω · velocity, with ω = 2π · frequency and ζ = damping.
            float frequency = Mathf.Lerp(tidiestFrequency, sloppiestFrequency, sloppiness);
            float damping = Mathf.Lerp(1f, sloppiestDamping, sloppiness);
            float omega = 2f * Mathf.PI * frequency;
            float dt = ctx.DeltaTime;

            // Solved implicitly (using the new velocity on the right-hand side) so it stays stable at any frequency;
            // the simple "velocity += acceleration · dt" blows up when ω · dt gets near 1.
            float stiffness = omega * omega;
            float drag = 2f * damping * omega;
            state.StickVelocity = (state.StickVelocity + stiffness * dt * (wanted - state.Stick))
                                  / (1f + drag * dt + stiffness * dt * dt);
            state.Stick += state.StickVelocity * dt;

            controls.Move = Vector2.ClampMagnitude(state.Stick, 1f);
        }
    }
}
