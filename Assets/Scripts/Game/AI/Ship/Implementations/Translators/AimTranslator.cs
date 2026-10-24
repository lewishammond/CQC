using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Turns the Facing intent into the aim stick, and the Trigger intent into the trigger. The aim stick is the direction
    /// the nose should point; the ship springs its nose there with limited turn power, so it lags a direction that keeps
    /// moving. This aims ahead by that lag while the wanted direction sweeps round (tracking a crossing target), and
    /// holds the nose still once it's within the facing tolerance. It only pulls the trigger while the nose is within
    /// the Trigger behaviour's accepted aim error, widened for sloppier pilots who spray.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Translators/Aim", order = -829)]
    public sealed class AimTranslator : ShipIntentTranslator<AimTranslator.State>
    {
        /// <summary>How the wanted direction has been moving.</summary>
        public sealed class State
        {
            public bool HasLast;
            public float LastHeading;
            /// <summary>Smoothed degrees per second the wanted direction turns, counter-clockwise positive.</summary>
            public float HeadingRate;
        }

        [Tooltip("How far ahead to aim while the wanted direction keeps turning, as a share of the ship's turn settle time. 0 = no lead, so the nose trails a crossing target.")]
        [SerializeField, Range(0f, 2f)] private float turnLead = 0.5f;

        [Tooltip("Most degrees the turn lead may add.")]
        [SerializeField, Range(0f, 45f)] private float maxTurnLeadDegrees = 15f;

        [Tooltip("Seconds the wanted direction's turn rate is smoothed over, so jitter doesn't turn into lead.")]
        [SerializeField, Range(0.01f, 1f)] private float rateSmoothing = 0.15f;

        [Tooltip("A jump in the wanted direction bigger than this in one step (degrees) is a new aim, not tracking, so the turn lead starts again.")]
        [SerializeField, Range(5f, 180f)] private float newAimDegrees = 30f;

        [Header("Trigger")]
        [Tooltip("Extra degrees of aim error the sloppiest pilot still fires at, on top of what the Trigger behaviour accepts.")]
        [SerializeField, Range(0f, 45f)] private float maxSprayDegrees = 10f;

        [Tooltip("How trigger-happy each skill is: 1 = the full spray above, 0 = fires only within the accepted error.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve sprayBySkill = SkillCurve.Falling();

        protected override void Translate(in ShipPilotContext ctx, State state, ref ShipControls controls)
        {
            ShipIntent intent = ctx.Intent;
            Vector2 wanted = Steering.SafeNormalize(intent.Facing.DirectionFrom(ctx.Self.Position));

            controls.Aim = AimStick(in ctx, state, wanted, intent.Facing.Tolerance);
            controls.PrimaryFire = ShouldFire(in ctx, in intent.Trigger, wanted);
        }

        private Vector2 AimStick(in ShipPilotContext ctx, State state, Vector2 wanted, float tolerance)
        {
            if (Steering.IsZero(wanted))
            {
                // No preference: release the stick so the ship damps its spin.
                state.HasLast = false;
                state.HeadingRate = 0f;
                return Vector2.zero;
            }

            TrackHeadingRate(in ctx, state, Vector2.SignedAngle(Vector2.up, wanted));

            float lead = state.HeadingRate * ctx.Kinematics.TurnSettleTime * turnLead;
            lead = Mathf.Clamp(lead, -maxTurnLeadDegrees, maxTurnLeadDegrees);
            Vector2 aim = Steering.Rotate(wanted, lead);

            // Close enough: aim where the nose already points, so it stops there instead of twitching.
            if (Vector2.Angle(ctx.Self.Forward, aim) <= tolerance)
                return ctx.Self.Forward;

            return aim;
        }

        private void TrackHeadingRate(in ShipPilotContext ctx, State state, float heading)
        {
            float dt = Mathf.Max(ctx.DeltaTime, 1e-4f);
            if (state.HasLast)
            {
                float step = Mathf.DeltaAngle(state.LastHeading, heading);
                if (Mathf.Abs(step) > newAimDegrees)
                {
                    state.HeadingRate = 0f;
                }
                else
                {
                    float blend = 1f - Mathf.Exp(-dt / rateSmoothing);
                    state.HeadingRate = Mathf.Lerp(state.HeadingRate, step / dt, blend);
                }
            }
            else
            {
                state.HeadingRate = 0f;
            }

            state.LastHeading = heading;
            state.HasLast = true;
        }

        private bool ShouldFire(in ShipPilotContext ctx, in TriggerIntent trigger, Vector2 wanted)
        {
            if (!trigger.WantsFire)
                return false;

            // Nothing to aim at: fire as the Trigger behaviour asked.
            if (Steering.IsZero(wanted))
                return true;

            // Facing already allows for the barrel, so compare the nose with where Facing wants it.
            float spray = maxSprayDegrees * sprayBySkill.Evaluate(ctx.Skill);
            return Vector2.Angle(ctx.Self.Forward, wanted) <= trigger.MaxAimError + spray;
        }
    }
}
