using System.Collections.Generic;
using CQC.Game.Physics;
using CQC.Game.Ship;
using CQC.Game.Weapons;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// Shot maths for deciding whether to pull the trigger: how likely a shot is to land, whether it could come back and
    /// hit us, and how much fire is heading our way. Plain physics, no skill or randomness; callers add the human part.
    /// </summary>
    public static class ShotAssessment
    {
        private const float SimulationStep = 1f / 30f;
        private const int MaxSimulationSteps = 120;

        /// <summary>
        /// The velocity <paramref name="move"/> is asking the ship to fly at. With no move wanted, a flight-assisted ship
        /// brakes to a stop and an unassisted one keeps drifting.
        /// </summary>
        public static Vector2 PlannedVelocity(in ShipSnapshot self, in MoveIntent move, IShipKinematics kinematics)
        {
            float topSpeed = kinematics != null ? kinematics.TopSpeed : self.Velocity.magnitude;
            switch (move.Mode)
            {
                case MoveMode.AtVelocity:
                    return move.Velocity;
                case MoveMode.ToPoint:
                    Vector2 to = move.Point - self.Position;
                    float distance = to.magnitude;
                    if (distance <= Mathf.Max(move.ArriveRadius, 1e-3f))
                        return Vector2.zero;
                    return to / distance * (topSpeed * Mathf.Lerp(0.3f, 1f, move.Urgency));
                default:
                    return kinematics != null && kinematics.FlightAssistOn ? Vector2.zero : self.Velocity;
            }
        }

        /// <summary>Closest distance between two points moving at constant velocity within <paramref name="maxSeconds"/>.</summary>
        /// <param name="offset">Position of one relative to the other now.</param>
        /// <param name="relativeVelocity">Velocity of one relative to the other.</param>
        public static float ClosestApproach(Vector2 offset, Vector2 relativeVelocity, float maxSeconds, out float seconds)
        {
            float speedSq = relativeVelocity.sqrMagnitude;
            seconds = speedSq > 1e-6f ? Mathf.Clamp(-Vector2.Dot(offset, relativeVelocity) / speedSq, 0f, Mathf.Max(0f, maxSeconds)) : 0f;
            return (offset + relativeVelocity * seconds).magnitude;
        }

        /// <summary>
        /// Chance (0..1) that a primary shot fired along the barrel right now lands on <paramref name="target"/>. Zero
        /// when the target is out of reach. Combines how close the shot passes (against the target's size, widened by
        /// splash), how far the target could dodge during the flight, and, when <paramref name="checkLineOfFire"/>,
        /// whether a wall is in the way.
        /// </summary>
        /// <param name="targetRadius">The target's hit radius, metres.</param>
        /// <param name="dodgeAcceleration">How hard the target can change course, m/s²; longer flights give it more room.</param>
        public static float HitChance(in ShipSnapshot self, in ShipSnapshot target, IShipArmament armament, float targetRadius,
            float dodgeAcceleration, bool checkLineOfFire, PhysicsBody ownBody, PhysicsBody targetBody)
        {
            if (armament == null || armament.PrimaryProjectileSpeed <= 0f || !self.IsValid || !target.IsValid)
                return 0f;
            if (!TargetPrediction.FiringSolution(in self, in target, armament, out _, out _))
                return 0f;

            float radius = Mathf.Max(0.01f, targetRadius + armament.PrimaryAreaRadius * 0.5f);
            Vector2 shotVelocity = armament.PrimaryFireDirection * armament.PrimaryProjectileSpeed + self.Velocity;
            Vector2 offset = armament.PrimaryMuzzlePosition - target.Position;
            float miss = ClosestApproach(offset, shotVelocity - target.Velocity, armament.PrimaryProjectileLifetime, out float seconds);

            // Full marks inside the target, nothing by three radii off.
            float aim = 1f - Mathf.InverseLerp(radius, radius * 3f, miss);
            if (aim <= 0f)
                return 0f;

            // Half a·t² is how far it could slide off its predicted path before the shot arrives.
            float wiggle = 0.5f * Mathf.Max(0f, dodgeAcceleration) * seconds * seconds;
            float dodge = radius / Mathf.Max(radius, wiggle);

            float clear = 1f;
            if (checkLineOfFire)
            {
                Vector2 muzzle = armament.PrimaryMuzzlePosition;
                Vector2 meet = TargetPrediction.PositionIn(in target, seconds);
                if (PhysicsUtils.TryRaycastBetween(PhysicsStepper2D.World, muzzle, meet, ownBody, targetBody,
                        PhysicsQuery.QueryFilter.defaultFilter, out PhysicsQuery.WorldCastResult blocker))
                {
                    // Blocked; splash still reaches when the shot bursts close enough to the target.
                    float splash = armament.PrimaryAreaRadius;
                    Vector2 burst = Vector2.Lerp(muzzle, meet, blocker.fraction);
                    clear = splash > 0f ? 1f - Mathf.Clamp01(Vector2.Distance(burst, meet) / (splash + targetRadius)) : 0f;
                }
            }

            return Mathf.Clamp01(aim * dodge * clear);
        }

        /// <summary>
        /// Risk (0..1) that a primary shot fired now comes back on us: either we fly into our own bullet (braking or
        /// reversing into the stream while it is still close) or, for splash weapons, the shot bursts on something close
        /// enough that the blast reaches us. Our ship eases towards <paramref name="plannedVelocity"/> at its real
        /// acceleration.
        /// </summary>
        /// <param name="ownRadius">Our hit radius, metres.</param>
        /// <param name="checkSplash">Raycast for what the shot would burst on (only matters with splash).</param>
        public static float SelfHitRisk(in ShipSnapshot self, Vector2 plannedVelocity, IShipKinematics kinematics,
            IShipArmament armament, float ownRadius, bool checkSplash, PhysicsBody ownBody)
        {
            if (armament == null || armament.PrimaryProjectileSpeed <= 0f || !self.IsValid)
                return 0f;

            float lifetime = armament.PrimaryProjectileLifetime;
            Vector2 shotVelocity = armament.PrimaryFireDirection * armament.PrimaryProjectileSpeed + self.Velocity;
            Vector2 shot = armament.PrimaryMuzzlePosition;
            float radius = Mathf.Max(0.01f, ownRadius);

            // Where the shot bursts, if it bursts on something before expiring and the weapon has splash.
            float splash = armament.PrimaryAreaRadius;
            float burstAt = float.PositiveInfinity;
            Vector2 burstPoint = default;
            if (checkSplash && splash > 0f)
            {
                Vector2 end = shot + shotVelocity * lifetime;
                if (PhysicsUtils.TryRaycastBetween(PhysicsStepper2D.World, shot, end, ownBody, default,
                        PhysicsQuery.QueryFilter.defaultFilter, out PhysicsQuery.WorldCastResult hit))
                {
                    burstPoint = Vector2.Lerp(shot, end, hit.fraction);
                    burstAt = Vector2.Distance(shot, burstPoint) / Mathf.Max(0.01f, shotVelocity.magnitude);
                }
            }

            float speedUp = kinematics != null ? kinematics.TopSpeed / Mathf.Max(0.05f, kinematics.AccelerationTime) : float.PositiveInfinity;
            float slowDown = kinematics != null ? kinematics.TopSpeed / Mathf.Max(0.05f, kinematics.StopTime) : float.PositiveInfinity;

            Vector2 position = self.Position;
            Vector2 velocity = self.Velocity;
            bool cleared = false;
            float risk = 0f;
            int steps = Mathf.Min(MaxSimulationSteps, Mathf.CeilToInt(lifetime / SimulationStep));
            for (int i = 1; i <= steps; i++)
            {
                float t = i * SimulationStep;
                Vector2 change = plannedVelocity - velocity;
                float rate = Vector2.Dot(change, velocity) < 0f ? slowDown : speedUp;
                velocity = Vector2.MoveTowards(velocity, plannedVelocity, rate * SimulationStep);
                position += velocity * SimulationStep;

                if (t >= burstAt)
                {
                    // The blast reaches whatever is inside the splash radius when it goes off.
                    float fromBlast = Vector2.Distance(position, burstPoint);
                    risk = Mathf.Max(risk, 1f - Mathf.Clamp01((fromBlast - radius) / splash));
                    break;
                }

                // Our own bullet ignores us until it has left the hull, so only count it coming back after that.
                float distance = Vector2.Distance(shot + shotVelocity * t, position);
                if (!cleared)
                {
                    cleared = distance > radius * 2f;
                    continue;
                }

                risk = Mathf.Max(risk, 1f - Mathf.Clamp01((distance - radius) / radius));
                if (risk >= 1f)
                    break;
            }

            return risk;
        }

        /// <summary>
        /// Damage from projectiles in flight that will pass within our radius (plus their splash) in the next
        /// <paramref name="horizonSeconds"/>, assuming everyone keeps their velocity. Our own shots never count. When
        /// <paramref name="onlyFrom"/> is set, only that ship's shots count.
        /// </summary>
        public static float IncomingDamage(in ShipSnapshot self, GameObject selfObject, float ownRadius, float horizonSeconds,
            Object onlyFrom = null)
        {
            if (!self.IsValid)
                return 0f;

            float total = 0f;
            IReadOnlyList<IProjectileInfo> projectiles = LiveProjectiles.All;
            for (int i = 0; i < projectiles.Count; i++)
            {
                IProjectileInfo projectile = projectiles[i];
                GameObject owner = projectile.Owner;
                if (owner != null && ShipThreatMemory.SameShip(owner, selfObject))
                    continue;
                if (onlyFrom != null && (owner == null || !ShipThreatMemory.SameShip(owner, onlyFrom)))
                    continue;

                float horizon = Mathf.Min(horizonSeconds, projectile.SecondsLeft);
                float miss = ClosestApproach(projectile.Position - self.Position, projectile.Velocity - self.Velocity, horizon, out _);
                if (miss <= ownRadius + projectile.AreaRadius)
                    total += projectile.Damage;
            }

            return total;
        }
    }
}
