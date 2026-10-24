using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Points the gun where the Facing channel's target will be when a shot gets there, using the primary weapon's real
    /// muzzle position, muzzle speed, lifetime and barrel direction, plus the velocity shots inherit from us. Out of
    /// range it points straight at the target. Sloppier pilots misjudge the lead, consistently for a few seconds at a
    /// time, the way people under- or over-lead.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Facing/Face Target (Lead)", order = -828)]
    public sealed class FaceTargetLead : ShipFacingBehaviour<FaceTargetLead.State>
    {
        /// <summary>This pilot's current lead judgement.</summary>
        public sealed class State
        {
            /// <summary>Multiplies the right lead: 1 = perfect, below = under-leads, above = over-leads.</summary>
            public float LeadScale = 1f;
            public float RejudgeAt;
        }

        [Tooltip("Degrees off the aim that count as on target; the aim translator holds the nose still inside it.")]
        [SerializeField, Range(0f, 10f)] private float tolerance = 0.5f;

        [Tooltip("How badly the sloppiest pilot judges lead: 0.5 = anywhere from half to one and a half times the right lead.")]
        [SerializeField, Range(0f, 1f)] private float maxLeadError = 0.5f;

        [Tooltip("Seconds a lead judgement lasts before the pilot judges it again (shortest, longest).")]
        [SerializeField] private Vector2 rejudgeSeconds = new(1.5f, 3.5f);

        [Tooltip("How badly each skill judges lead: 1 = the full error above, 0 = perfect lead.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve leadErrorBySkill = SkillCurve.Falling();

        protected override void Enter(in ShipPilotContext ctx, State state) => Judge(in ctx, state);

        protected override void Tick(in ShipPilotContext ctx, State state, ref FacingIntent facing)
        {
            if (!ctx.HasTarget)
            {
                // Lost it: keep the nose along our travel rather than freezing on a stale bearing.
                if (!Steering.IsZero(ctx.Self.Velocity))
                    facing.Face(ctx.Self.Velocity.normalized, tolerance);
                return;
            }

            if (ctx.Time >= state.RejudgeAt)
                Judge(in ctx, state);

            ShipSnapshot target = ctx.Target.Perceived;
            IShipArmament armament = ctx.Armament;
            if (armament == null)
            {
                facing.LookAt(target.Position, tolerance);
                return;
            }

            Vector2 muzzle = armament.PrimaryMuzzlePosition;
            Vector2 fireDirection;
            if (TargetPrediction.FiringSolution(ctx.Self, in target, armament, out _, out float seconds))
            {
                // Lead for the judged flight time instead of the true one; the rest is the real shot physics.
                Vector2 relative = target.Velocity - ctx.Self.Velocity;
                Vector2 aim = target.Position - muzzle + relative * (seconds * state.LeadScale);
                fireDirection = Steering.SafeNormalize(aim);
            }
            else
            {
                fireDirection = Steering.Direction(muzzle, target.Position, ctx.Self.Forward);
            }

            if (Steering.IsZero(fireDirection))
                fireDirection = Steering.Direction(ctx.Self.Position, target.Position, ctx.Self.Forward);

            Vector2 nose = TargetPrediction.NoseForFireDirection(ctx.Self.Forward, armament.PrimaryFireDirection, fireDirection);
            facing.Face(nose, tolerance);
        }

        private void Judge(in ShipPilotContext ctx, State state)
        {
            float error = maxLeadError * leadErrorBySkill.Evaluate(ctx.Skill);
            state.LeadScale = SkillCurve.IsOff(error) ? 1f : 1f + ctx.Random.Range(-error, error);
            float shortest = Mathf.Max(0.1f, Mathf.Min(rejudgeSeconds.x, rejudgeSeconds.y));
            float longest = Mathf.Max(shortest, Mathf.Max(rejudgeSeconds.x, rejudgeSeconds.y));
            state.RejudgeAt = ctx.Time + ctx.Random.Range(shortest, longest);
        }
    }
}
