using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// A thumb flicking the aim stick: it swings to the new direction and past it before settling back, so big turns
    /// onto a target overshoot. Sloppier pilots swing slower and overshoot further.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Aim Overshoot", order = -814)]
    public sealed class AimOvershoot : ShipHumaniser<AimOvershoot.State>
    {
        /// <summary>Where the simulated thumb points (heading, degrees) and how fast it's turning.</summary>
        public sealed class State
        {
            public bool Active;
            public float Heading;
            public float HeadingVelocity;
        }

        [Tooltip("How quickly the aim follows at the sloppiest, in swings per second (Hz).")]
        [SerializeField, Range(0.5f, 10f)] private float sloppiestFrequency = 2f;

        [Tooltip("How quickly the aim follows at the tidiest, in swings per second (Hz).")]
        [SerializeField, Range(0.5f, 30f)] private float tidiestFrequency = 10f;

        [Tooltip("Damping at the sloppiest: 1 = no overshoot, lower = more overshoot and wobble.")]
        [SerializeField, Range(0.1f, 1f)] private float sloppiestDamping = 0.4f;

        [Tooltip("How sloppy each skill is: 1 = the sloppiest settings above, 0 = no swing at all.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve sloppinessBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            if (Steering.IsZero(controls.Aim))
            {
                // Stick released: the next aim starts from the nose.
                state.Active = false;
                return;
            }

            float wanted = Vector2.SignedAngle(Vector2.up, controls.Aim);
            if (!state.Active)
            {
                state.Active = true;
                state.Heading = ctx.Self.HeadingDegrees;
                state.HeadingVelocity = 0f;
            }

            float sloppiness = sloppinessBySkill.Evaluate(ctx.Skill);
            if (SkillCurve.IsOff(sloppiness))
            {
                // Perfect pilot: no swing. Keep the state in step so turning sloppiness up later doesn't jolt.
                state.Heading = wanted;
                state.HeadingVelocity = 0f;
                return;
            }

            // A damped spring on the aim angle, solved implicitly so it stays stable at any frequency
            // (see StickSpring): acceleration = ω² · error − 2ζω · velocity.
            float frequency = Mathf.Lerp(tidiestFrequency, sloppiestFrequency, sloppiness);
            float damping = Mathf.Lerp(1f, sloppiestDamping, sloppiness);
            float omega = 2f * Mathf.PI * frequency;
            float dt = ctx.DeltaTime;
            float stiffness = omega * omega;
            float drag = 2f * damping * omega;

            float error = Mathf.DeltaAngle(state.Heading, wanted);
            state.HeadingVelocity = (state.HeadingVelocity + stiffness * dt * error)
                                    / (1f + drag * dt + stiffness * dt * dt);
            state.Heading = Mathf.Repeat(state.Heading + state.HeadingVelocity * dt + 180f, 360f) - 180f;

            controls.Aim = Steering.FromHeading(state.Heading);
        }
    }
}
