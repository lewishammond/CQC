using CQC.Game.Ship;
using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Turns a bot's <see cref="BotIntent"/> into stick and button input, the way a human would: it steers around walls,
    /// leads targets with its skill's aim error, and only pulls the trigger when lined up.
    /// </summary>
    public sealed class BotPilot
    {
        private const float SensorInterval = 0.06f;
        private const float MinSensorRange = 4f;
        // How much the stick works against the current velocity to reach the wanted one.
        private const float VelocityCorrection = 0.75f;

        private readonly BotContext bot;
        private readonly float noisePhaseA;
        private readonly float noisePhaseB;
        private float alignedSince = float.PositiveInfinity;
        private float firingUntil = float.NegativeInfinity;

        public BotPilot(BotContext bot, float noiseSeed)
        {
            this.bot = bot;
            noisePhaseA = noiseSeed * 17.3f;
            noisePhaseB = noiseSeed * 41.7f;
        }

        public INavigator Navigator { get; set; } = new DirectNavigator();

        /// <summary>What the pilot is doing, for gizmos and the debugger.</summary>
        public Vector2 DesiredVelocity { get; private set; }
        public Vector2 SteeredDirection { get; private set; }
        public Vector2 AimDirection { get; private set; }
        public Vector2 LeadPoint { get; private set; }
        public float AimErrorDegrees { get; private set; }
        public bool Firing { get; private set; }

        /// <summary>Produces this step's controls.</summary>
        public ShipControlFrame Fly()
        {
            var self = bot.Self;
            float topSpeed = bot.Movement != null && bot.Movement.TopSpeed > 0f ? bot.Movement.TopSpeed : 12f;

            if (bot.Sensor.IsDue(bot.Time, SensorInterval))
                bot.Sensor.Refresh(self.Position, self.Radius,
                    Mathf.Max(MinSensorRange, topSpeed * bot.Skill.AvoidanceLookahead + self.Radius * 2f), bot.Time);

            var frame = new ShipControlFrame();
            frame.Move = ComputeMove(self, topSpeed);
            frame.Aim = ComputeAim(self, frame.Move, out bool fireAllowed);
            frame.Held = bot.Intent.HeldButtons;
            Firing = UpdateTrigger(fireAllowed);
            if (Firing)
                frame.Held |= ShipButtons.PrimaryFire.Mask;
            return frame;
        }

        /// <summary>Forgets trigger and aim state (when the bot stops acting).</summary>
        public void Reset()
        {
            alignedSince = float.PositiveInfinity;
            firingUntil = float.NegativeInfinity;
            Firing = false;
            DesiredVelocity = SteeredDirection = AimDirection = Vector2.zero;
        }

        private Vector2 ComputeMove(in AgentData self, float topSpeed)
        {
            var intent = bot.Intent.Move;
            DesiredVelocity = DesiredVelocityFor(intent, self, topSpeed);
            if (intent.Mode == MoveMode.None) {
                SteeredDirection = Vector2.zero;
                return Vector2.zero;
            }

            float speed = DesiredVelocity.magnitude;
            var steering = new ContextSteering.Input {
                Position = self.Position,
                Velocity = self.Velocity,
                Radius = self.Radius,
                DesiredDirection = speed > 0.001f ? DesiredVelocity / speed : Vector2.zero,
                DesiredSpeed = speed,
                Lookahead = bot.Skill.AvoidanceLookahead,
                SelfId = self.Id,
            };
            var direction = ContextSteering.Solve(steering, bot.Sensor, bot.World.Agents, out float speedScale);
            SteeredDirection = direction;
            var wanted = direction * (speed * speedScale);
            var move = wanted / topSpeed + (wanted - self.Velocity) / topSpeed * VelocityCorrection;
            return Vector2.ClampMagnitude(move, 1f);
        }

        private Vector2 DesiredVelocityFor(in MoveIntent intent, in AgentData self, float topSpeed)
        {
            float throttle = intent.Throttle > 0f ? Mathf.Clamp01(intent.Throttle) : 1f;
            float maxSpeed = topSpeed * throttle;
            var goal = intent.Mode is MoveMode.Seek or MoveMode.Arrive or MoveMode.Orbit
                ? Navigator.NextWaypoint(self.Position, intent.Point)
                : intent.Point;
            var offset = goal - self.Position;
            float distance = offset.magnitude;
            var toward = distance > 0.001f ? offset / distance : Vector2.zero;

            switch (intent.Mode) {
                case MoveMode.Seek:
                    return toward * maxSpeed;
                case MoveMode.Arrive: {
                    float gap = distance - intent.Range;
                    // Brake so as to stop on the ring: v = √(2·a·d), with the ship's rough braking.
                    float braking = topSpeed * 1.2f;
                    float speed = Mathf.Min(maxSpeed, Mathf.Sqrt(2f * braking * Mathf.Abs(gap)));
                    if (Mathf.Abs(gap) < 0.5f)
                        speed = 0f;
                    return (gap >= 0f ? toward : -toward) * speed;
                }
                case MoveMode.Flee:
                    return -toward * maxSpeed;
                case MoveMode.Orbit: {
                    var tangent = intent.Clockwise ? new Vector2(toward.y, -toward.x) : new Vector2(-toward.y, toward.x);
                    float radialError = distance - Mathf.Max(0.5f, intent.Range);
                    float radial = Mathf.Clamp(radialError * 0.4f, -1f, 1f);
                    return Vector2.ClampMagnitude(tangent * (maxSpeed * 0.85f) + toward * (radial * topSpeed * 0.6f), maxSpeed);
                }
                case MoveMode.Velocity:
                    return Vector2.ClampMagnitude(intent.Velocity, topSpeed);
                default:
                    return Vector2.zero;
            }
        }

        private Vector2 ComputeAim(in AgentData self, Vector2 move, out bool fireAllowed)
        {
            fireAllowed = false;
            var aim = bot.Intent.Aim.Mode != AimMode.None ? bot.Intent.Aim : bot.Intent.Facing;
            Vector2 direction;
            switch (aim.Mode) {
                case AimMode.Direction:
                    direction = aim.Direction;
                    fireAllowed = true;
                    break;
                case AimMode.Point:
                    direction = aim.Point - self.Position;
                    LeadPoint = aim.Point;
                    fireAllowed = true;
                    break;
                case AimMode.Agent:
                    direction = AimAtAgent(self, aim, out fireAllowed);
                    break;
                default:
                    // Face where we're going (thrust is strongest forwards); keep the heading when idle.
                    direction = move.sqrMagnitude > 0.04f ? move : Vector2.zero;
                    break;
            }

            if (direction.sqrMagnitude < 0.0001f) {
                AimDirection = Vector2.zero;
                fireAllowed = false;
                return Vector2.zero;
            }

            direction = direction.normalized;
            AimDirection = direction;
            if (fireAllowed) {
                float angle = Vector2.Angle(self.Forward, direction);
                fireAllowed = bot.Intent.Fire && angle <= bot.Skill.FireToleranceDegrees;
            }
            return direction;
        }

        private Vector2 AimAtAgent(in AgentData self, in AimIntent aim, out bool canHit)
        {
            canHit = false;
            int memory = bot.Memory.IndexOf(aim.AgentId);
            if (memory < 0)
                return Vector2.zero;

            ref var record = ref bot.Memory[memory];
            var targetPosition = record.EstimatePosition(bot.Time);
            var targetVelocity = record.LastVelocity;
            var muzzle = self.Position;
            float speed = 0f, lifetime = 0f;
            var inherited = Vector2.zero;
            if (bot.Shooting != null && bot.Shooting.TryGetProjectileInfo(out IProjectileWeaponInfo weapon)) {
                speed = weapon.ProjectileSpeed;
                lifetime = weapon.ProjectileLifetime;
                if (weapon.InheritsOwnerVelocity)
                    inherited = self.Velocity;
                if (weapon.Muzzle != null)
                    muzzle = weapon.Muzzle.position;
            }

            var aimPoint = targetPosition;
            bool inRange = false;
            if (aim.Lead && speed > 0f) {
                // A less skilled pilot under-leads: blend the target's velocity towards the shooter's.
                var perceivedVelocity = Vector2.Lerp(inherited, targetVelocity, bot.Skill.LeadAccuracy);
                inRange = AimSolver.TryIntercept(muzzle, inherited, speed, targetPosition, perceivedVelocity,
                    lifetime * 1.05f, out aimPoint, out _);
            } else if (speed > 0f) {
                inRange = Vector2.Distance(muzzle, targetPosition) <= (speed + inherited.magnitude) * lifetime;
            }
            LeadPoint = aimPoint;

            var toAim = aimPoint - self.Position;
            AimErrorDegrees = AimError(self, targetPosition, targetVelocity);
            var direction = Rotate(toAim, AimErrorDegrees);
            canHit = record.Visible && inRange;
            return direction;
        }

        private float AimError(in AgentData self, Vector2 targetPosition, Vector2 targetVelocity)
        {
            var skill = bot.Skill;
            if (skill.AimErrorDegrees <= 0f && skill.AimErrorFromMotion <= 0f)
                return 0f;

            var offset = targetPosition - self.Position;
            float distance = Mathf.Max(1f, offset.magnitude);
            var relative = targetVelocity - self.Velocity;
            float crossingRate = Mathf.Abs(offset.x * relative.y - offset.y * relative.x) / (distance * distance) * Mathf.Rad2Deg;
            float settle = skill.AimSettleTime > 0f
                ? 1f + 2f * Mathf.Clamp01(1f - (bot.Time - bot.Blackboard.TargetChangedTime) / skill.AimSettleTime)
                : 1f;
            float amplitude = (skill.AimErrorDegrees + skill.AimErrorFromMotion * crossingRate / 90f) * settle;
            float t = bot.Time;
            float noise = 0.6f * Mathf.Sin(1.7f * t + noisePhaseA) + 0.4f * Mathf.Sin(3.1f * t + noisePhaseB);
            return amplitude * noise;
        }

        private bool UpdateTrigger(bool aligned)
        {
            float now = bot.Time;
            if (aligned) {
                if (float.IsPositiveInfinity(alignedSince))
                    alignedSince = now;
            } else {
                alignedSince = float.PositiveInfinity;
            }

            bool pull = aligned && now - alignedSince >= bot.Skill.TriggerDelay;
            if (pull)
                firingUntil = Mathf.Max(firingUntil, now + bot.Skill.MinBurstTime);
            // Finish a burst only while still meaning to shoot.
            return pull || (bot.Intent.Fire && now < firingUntil);
        }

        private static Vector2 Rotate(Vector2 v, float degrees)
        {
            if (degrees == 0f)
                return v;
            float radians = degrees * Mathf.Deg2Rad;
            float cos = Mathf.Cos(radians), sin = Mathf.Sin(radians);
            return new Vector2(v.x * cos - v.y * sin, v.x * sin + v.y * cos);
        }
    }
}
