using CQC.Game.AI.Utility.Curves;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Teams;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Holds the trigger on the Trigger channel's target. The aim translator only lets shots go while the barrel is within
    /// the target's apparent size plus some slack (more slack for sloppier pilots). Brains tick slower than the pilot, so
    /// every step it also re-checks whether the shot would come back on us given where we are flying, and holds fire
    /// above a risk limit that tightens as our health drops.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Trigger/Fire At Target", order = -827)]
    public sealed class FireAtTarget : ShipTriggerBehaviour<FireAtTarget.State>
    {
        /// <summary>Per-ship lookups, found once on Enter.</summary>
        public sealed class State
        {
            public ShipHealth Health;
            public PhysicsBody OwnBody;
        }

        [Tooltip("The target's hit radius, metres; sets how far off the barrel can be and still count as on target.")]
        [SerializeField, Min(0.05f)] private float targetRadius = 0.75f;

        [Tooltip("Our hit radius, metres, for the self-hit check.")]
        [SerializeField, Min(0.05f)] private float ownRadius = 0.75f;

        [Tooltip("Extra degrees of aim error accepted on top of the target's apparent size.")]
        [SerializeField, Range(0f, 30f)] private float aimSlack = 1f;

        [Tooltip("Further degrees the sloppiest pilot accepts (fires when roughly lined up).")]
        [SerializeField, Range(0f, 45f)] private float sloppySlack = 8f;

        [Tooltip("How much of the sloppy slack each skill takes: 1 = all of it, 0 = none.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve sloppySlackBySkill = SkillCurve.Falling();

        [Tooltip("Self-hit risk (0..1) we still fire through at full health. High = barely cares.")]
        [SerializeField, Range(0f, 1f)] private float riskLimitAtFullHealth = 0.9f;

        [Tooltip("Self-hit risk (0..1) we still fire through at almost no health. Low = won't risk it at all.")]
        [SerializeField, Range(0f, 1f)] private float riskLimitAtNoHealth = 0.05f;

        [Tooltip("How far full boldness (late and behind) raises the self-hit risk limit toward 1.")]
        [SerializeField, Range(0f, 1f)] private float boldRiskShare = 0.6f;

        protected override void Enter(in ShipPilotContext ctx, State state)
        {
            state.Health = ctx.Owner != null ? ctx.Owner.GetComponentInParent<ShipHealth>() : null;
            if (state.Health == null && ctx.Owner != null)
                state.Health = ctx.Owner.GetComponentInChildren<ShipHealth>();
            state.OwnBody = WallProbe.FindOwnBody(ctx.Owner);
        }

        protected override void Tick(in ShipPilotContext ctx, State state, ref TriggerIntent trigger)
        {
            IShipArmament armament = ctx.Armament;
            if (!ctx.HasTarget || armament == null || armament.PrimaryProjectileSpeed <= 0f)
            {
                trigger.Hold();
                return;
            }

            if (WouldHitUs(in ctx, state, armament) || WouldHitTeammate(in ctx, state, armament))
            {
                trigger.Hold();
                return;
            }

            float distance = Vector2.Distance(armament.PrimaryMuzzlePosition, ctx.Target.Perceived.Position);
            float apparentSize = Mathf.Atan2(targetRadius, Mathf.Max(0.01f, distance)) * Mathf.Rad2Deg;
            float slack = aimSlack + sloppySlack * sloppySlackBySkill.Evaluate(ctx.Skill);
            trigger.Fire(apparentSize + slack);
        }

        private bool WouldHitUs(in ShipPilotContext ctx, State state, IShipArmament armament)
        {
            ShipSnapshot self = ctx.Self;
            MoveIntent move = ctx.Intent.Move;
            Vector2 planned = ShotAssessment.PlannedVelocity(in self, in move, ctx.Kinematics);
            float risk = ShotAssessment.SelfHitRisk(in self, planned, ctx.Kinematics, armament, ownRadius,
                armament.PrimaryAreaRadius > 0f, state.OwnBody);
            if (risk <= 0f)
                return false;

            float health = state.Health != null ? state.Health.Normalized : 1f;
            float limit = Mathf.Lerp(riskLimitAtNoHealth, riskLimitAtFullHealth, health);
            // Desperate pilots (late and behind) accept more risk of catching their own shots.
            limit = Mathf.Lerp(limit, 1f, ctx.Boldness * boldRiskShare);
            return risk > limit;
        }

        /// <summary>With friendly fire on, holds when a teammate is the first thing on the line to the target.</summary>
        private static bool WouldHitTeammate(in ShipPilotContext ctx, State state, IShipArmament armament)
        {
            if (!FriendlyFire.Enabled || ctx.Owner == null)
                return false;
            if (!PhysicsUtils.TryRaycastBetween(PhysicsStepper2D.World, armament.PrimaryMuzzlePosition,
                    ctx.Target.Perceived.Position, state.OwnBody, default, PhysicsQuery.QueryFilter.defaultFilter,
                    out PhysicsQuery.WorldCastResult hit))
                return false;
            Transform hitTransform = hit.shape.body.transformObject;
            return hitTransform != null && ShipTeam.AreTeammates(ctx.Owner, hitTransform.gameObject);
        }
    }
}
