using System.Collections.Generic;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Presses dash to sidestep a shot about to hit: picks the projectile that will pass closest soonest and dashes to
    /// the side that takes the hull away from its line. Sloppier pilots notice fewer shots and wait longer between tries.
    /// Writes only <see cref="ShipControls.Dash"/> / <see cref="ShipControls.DashSide"/>; put it after the move/aim
    /// translators in the profile's list.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Translators/Dodge", order = -828)]
    public sealed class DodgeTranslator : ShipIntentTranslator<DodgeTranslator.State>
    {
        public sealed class State
        {
            public float NextTryTime;
            public float NextDashTime;
        }

        [Tooltip("Hull radius a shot must pass within to count as a hit.")]
        [SerializeField, Min(0.1f)] private float ownRadius = 0.75f;

        [Tooltip("Only shots arriving within this many seconds are worth dashing from; later ones can be steered round.")]
        [SerializeField, Range(0.05f, 1f)] private float horizonSeconds = 0.3f;

        [Tooltip("Ignore shots weaker than this (damage). Keeps energy for real threats.")]
        [SerializeField, Min(0f)] private float minDamage;

        [Tooltip("Chance to react to a threatening shot at each skill (0..1). Rolled once per try.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve dodgeChanceBySkill =
            new(new ShapedResponseCurve(ResponseShape.Linear, 0f, 1f, flip: false));

        [Tooltip("Highest chance to dodge (at the curve's peak). Keeps even the best bots from dodging every shot.")]
        [SerializeField, Range(0f, 1f)] private float maxDodgeChance = 0.3f;

        [Tooltip("Seconds between tries at the worst skill (after a failed roll).")]
        [SerializeField, Range(0f, 3f)] private float slowestRetrySeconds = 1.2f;

        [Tooltip("Seconds between tries at the best skill.")]
        [SerializeField, Range(0f, 3f)] private float fastestRetrySeconds = 0.6f;

        [Tooltip("Seconds after a dash before the bot may dash again, at any skill.")]
        [SerializeField, Range(0f, 10f)] private float dashCooldownSeconds = 3f;

        [Tooltip("Energy (0..1 of full) the bot keeps for shooting: it won't dash below this.")]
        [SerializeField, Range(0f, 1f)] private float keepEnergy01 = 0.5f;

        protected override void Translate(in ShipPilotContext ctx, State state, ref ShipControls controls)
        {
            IShipKinematics kinematics = ctx.Kinematics;
            if (kinematics == null || !kinematics.CanAffordDash || !ctx.Self.IsValid)
                return;
            if (ctx.Time < state.NextTryTime || ctx.Time < state.NextDashTime)
                return;
            if (ctx.Armament != null && ctx.Armament.PrimaryEnergy01 < keepEnergy01)
                return;
            if (!TryFindThreat(in ctx, out Vector2 missOffset))
                return;

            state.NextTryTime = ctx.Time + Mathf.Lerp(slowestRetrySeconds, fastestRetrySeconds, Mathf.Clamp01(ctx.Skill));
            if (!ctx.Random.Chance(maxDodgeChance * dodgeChanceBySkill.Evaluate(ctx.Skill)))
                return;
            state.NextDashTime = ctx.Time + dashCooldownSeconds;

            // The shot passes the hull on the missOffset side of its line (offset from shot to ship at closest
            // approach), so dashing along it widens the miss.
            Vector2 right = ShipMovement.DashRight(ctx.Self.HeadingDegrees);
            float lean = Vector2.Dot(missOffset, right);
            controls.Dash = true;
            controls.DashSide = lean > 0f ? 1 : lean < 0f ? -1 : (ctx.Random.Sign() > 0f ? 1 : -1);
        }

        // Soonest shot that will hit; missOffset = ship minus shot at closest approach.
        private bool TryFindThreat(in ShipPilotContext ctx, out Vector2 missOffset)
        {
            missOffset = Vector2.zero;
            ShipSnapshot self = ctx.Self;
            float soonest = float.MaxValue;
            IReadOnlyList<IProjectileInfo> projectiles = LiveProjectiles.All;
            for (int i = 0; i < projectiles.Count; i++)
            {
                IProjectileInfo projectile = projectiles[i];
                if (projectile.Damage < minDamage)
                    continue;
                GameObject owner = projectile.Owner;
                if (owner != null && ShipThreatMemory.SameShip(owner, ctx.Owner))
                    continue;

                Vector2 offset = projectile.Position - self.Position;
                Vector2 relative = projectile.Velocity - self.Velocity;
                float horizon = Mathf.Min(horizonSeconds, projectile.SecondsLeft);
                float miss = ShotAssessment.ClosestApproach(offset, relative, horizon, out float seconds);
                if (miss > ownRadius + projectile.AreaRadius || seconds >= soonest)
                    continue;

                soonest = seconds;
                missOffset = -(offset + relative * seconds);
            }
            return soonest < float.MaxValue;
        }
    }
}
