using System;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// How a ship flies. Every stat is in units/second, seconds or degrees, so the same numbers feel the same
    /// on any hull regardless of mass (mass only matters when ships collide).
    /// Edit through the custom inspector: feel sliders up top, live response graphs, raw stats below.
    /// </summary>
    [CreateAssetMenu(fileName = "Ship Movement", menuName = "CQC/Ship Movement Profile", order = 0)]
    public class ShipMovementProfile : ScriptableObject
    {
        [Header("Handling (Flight Assist On)")]
        [Tooltip("Cruise speed when flying straight ahead, in units per second.")]
        [SerializeField, Min(0.1f)] internal float topSpeed = 12f;
        [Tooltip("Seconds from standstill to 90% of top speed. Speed builds fast at first then eases in, like thrust against drag.")]
        [SerializeField, Min(0.01f)] internal float accelTime = 1.5f;
        [Tooltip("Seconds to stop from top speed after letting go of the stick. The ship glides to a halt.")]
        [SerializeField, Min(0.01f)] internal float stopTime = 1.9f;
        [Tooltip("How fast sideways slide fades when you change direction, relative to drag. 0 = keeps all its momentum; 1 = same as drag; higher = tight.")]
        [SerializeField, Range(0f, 4f)] internal float grip = 0.3f;
        [Tooltip("Speed multiplier when moving sideways to the nose.")]
        [SerializeField, Range(0f, 1f)] internal float strafeEfficiency = 0.65f;
        [Tooltip("Speed multiplier when moving directly away from the nose.")]
        [SerializeField, Range(0f, 1f)] internal float reverseEfficiency = 0.5f;

        [Header("Engines")]
        [Tooltip("The most the engines can change velocity per second (units/second²). Lower = hits, slides and overspeed take longer to fight off.")]
        [SerializeField, Min(1f)] internal float thrustAuthority = 65f;
        [Tooltip("How much the ship's mass slows its engines down. 0 = mass only matters in collisions; 1 = fully Newtonian (twice the mass, half the push).")]
        [SerializeField, Range(0f, 1f)] internal float massInfluence = 0.5f;
        [Tooltip("Seconds the engines stay weakened after being knocked by a hit.")]
        [SerializeField, Range(0f, 1f)] internal float impactStagger = 0.5f;
        [Tooltip("Engine strength right after a hit, as a fraction of normal.")]
        [SerializeField, Range(0f, 1f)] internal float staggerAuthority = 0.15f;

        [Header("Turning")]
        [Tooltip("Roughly how many seconds the nose takes to settle on the aim direction.")]
        [SerializeField, Min(0.01f)] internal float turnSettleTime = 0.28f;
        [Tooltip("1 = settles without overshooting; lower lets the nose swing past the aim and come back.")]
        [SerializeField, Range(0.3f, 1f)] internal float turnDamping = 0.6f;
        [Tooltip("How fast spin can build up or bleed off, in degrees/second². Lower = big turns wind up and swing.")]
        [SerializeField, Min(10f)] internal float turnAuthority = 1300f;
        [Tooltip("Turn speed cap in degrees per second. Lower makes big turns feel heavier.")]
        [SerializeField, Min(1f)] internal float maxTurnRate = 380f;

        [Header("Drift (Flight Assist Off)")]
        [Tooltip("Thrust along the nose in units/second². The stick is the throttle; the aim picks the direction.")]
        [SerializeField, Min(0f)] internal float driftThrustAccel = 28f;
        [Tooltip("Speed cap while drifting.")]
        [SerializeField, Min(0.1f)] internal float driftMaxSpeed = 18f;
        [Tooltip("Fraction of speed lost per second while drifting. 0 = pure Newtonian.")]
        [SerializeField, Range(0f, 3f)] internal float driftDrag = 0.15f;

        [Header("Boost (Hold)")]
        [Tooltip("Top speed and acceleration multiplier while boost is held.")]
        [SerializeField, Range(1f, 3f)] internal float boostSpeedMultiplier = 1.5f;
        [Tooltip("Energy drained per second while boosting.")]
        [SerializeField, Min(0f)] internal float boostDrainPerSecond = 40f;
        [Tooltip("Seconds the button must be held before boost starts (the dash plays first).")]
        [SerializeField, Min(0f)] internal float boostHoldDelay = 0.15f;

        [Header("Dash (Press)")]
        [Tooltip("Speed snapped to at the start of a dash.")]
        [SerializeField, Min(0f)] internal float dashSpeed = 30f;
        [Tooltip("Seconds the dash holds its speed.")]
        [SerializeField, Min(0.01f)] internal float dashDuration = 0.15f;
        [Tooltip("Energy spent per dash.")]
        [SerializeField, Min(0f)] internal float dashCost = 35f;
        [Tooltip("Seconds after a dash ends before another dash is allowed.")]
        [SerializeField, Min(0f)] internal float dashCooldown = 0.4f;
        [Tooltip("Seconds to bleed back from dash speed to top speed after the dash.")]
        [SerializeField, Min(0.01f)] internal float dashRecoverTime = 0.45f;

        [Header("Energy")]
        [SerializeField, Min(1f)] internal float energyMax = 100f;
        [SerializeField, Min(0f)] internal float energyRegenPerSecond = 30f;
        [Tooltip("Seconds after boosting or dashing before energy starts refilling.")]
        [SerializeField, Min(0f)] internal float regenDelay = 0.6f;

        [Header("Personality: Momentum")]
        [Tooltip("How much speed survives a change of direction. 0 = sideways speed is scrubbed off; 1 = it swings into the new heading (carving).")]
        [SerializeField, Range(0f, 1f)] internal float momentumCarry = 0.7f;
        [Tooltip("Top speed lost while turning hard (at the turn-rate cap). 0 = carves freely; 0.5 = halves speed in a hard turn.")]
        [SerializeField, Range(0f, 0.8f)] internal float turnSpeedPenalty = 0.1f;
        [Tooltip("Seconds for the ship to respond fully to a new stick direction. 0 = instant; heavy ships wind up.")]
        [SerializeField, Range(0f, 0.3f)] internal float inputWindUp;

        [Header("Personality: Acceleration Shape")]
        [Tooltip("-1 = builds up slowly then surges; 0 = even; +1 = punchy launch that tapers off. Total time stays about Accel Time.")]
        [SerializeField, Range(-1f, 1f)] internal float accelCurve = 0.3f;
        [Tooltip("-1 = glides then grabs; 0 = even; +1 = slams on the brakes then eases. Total time stays about Stop Time.")]
        [SerializeField, Range(-1f, 1f)] internal float brakeCurve;

        [Header("Personality: Turning At Speed")]
        [Tooltip("Turn speed multiplier when nearly stopped (pivot like a turret).")]
        [SerializeField, Range(1f, 3f)] internal float pivotTurnMultiplier = 1.25f;
        [Tooltip("Turn speed multiplier at top speed. Below 1 makes fast ships swing wide.")]
        [SerializeField, Range(0.3f, 1f)] internal float highSpeedTurnMultiplier = 0.9f;

        [Header("Personality: Drift Handling (Flight Assist Off)")]
        [Tooltip("How fast thrust swings an existing slide toward the nose, in units/second². 0 = committed drifts.")]
        [SerializeField, Range(0f, 80f)] internal float driftSteering = 8f;
        [Tooltip("Turn speed multiplier while drifting (handy for shooting backwards mid-slide).")]
        [SerializeField, Range(0.5f, 2f)] internal float driftTurnMultiplier = 1.15f;
        [Tooltip("Blend toward flight assist while drifting: bleeds slide and coasts to a stop. 0 = pure drift.")]
        [SerializeField, Range(0f, 1f)] internal float driftAssist;

        [Header("Personality: Physical Presence")]
        [Tooltip("Collision mass relative to the hull's authored mass. Heavier ships shove others and shrug off hits; handling is unaffected.")]
        [SerializeField, Range(0.25f, 4f)] internal float collisionMassScale = 1f;
        [Tooltip("How much the ship bounces off walls and ships. 0 = thuds, 1 = ricochets.")]
        [SerializeField, Range(0f, 1f)] internal float bounciness = 0.6f;
        [Tooltip("Grip against walls. 0 = slides along them, 1 = grinds to a halt on contact.")]
        [SerializeField, Range(0f, 1f)] internal float wallFriction = 0.2f;
        [Tooltip("How much harder hits spin the ship than the raw physics would. 1 = realistic; higher = glancing blows knock the nose round.")]
        [SerializeField, Range(1f, 3f)] internal float impactSpin = 1.5f;

        [Header("Feel Targets")]
        [Tooltip("What this ship should feel like. Graphs, the playtest harness and tests check against these.")]
        [SerializeField] internal ShipFeelTargets targets = ShipFeelTargets.Default;

        internal ShipFeelTargets Targets => targets;

        internal ShipFlightTuning CreateTuning(bool flightAssist)
        {
            return new ShipFlightTuning
            {
                FlightAssist = flightAssist,
                ThrustAuthority = thrustAuthority / Mathf.Pow(Mathf.Max(0.01f, collisionMassScale), massInfluence),
                TurnAuthority = turnAuthority / Mathf.Pow(Mathf.Max(0.01f, collisionMassScale), massInfluence),
                StaggerAuthority = staggerAuthority,
                TurnDamping = turnDamping,
                TopSpeed = topSpeed,
                Acceleration = topSpeed / Mathf.Max(0.01f, accelTime),
                Drag = Mathf.Log(10f) / Mathf.Max(0.01f, accelTime),
                StopTime = stopTime,
                Deceleration = topSpeed / Mathf.Max(0.01f, stopTime),
                Grip = grip,
                StrafeEfficiency = strafeEfficiency,
                ReverseEfficiency = reverseEfficiency,
                TurnStiffness = ShipFlightModel.StiffnessFromSettleTime(turnSettleTime),
                MaxTurnRate = maxTurnRate,
                DriftAcceleration = driftThrustAccel,
                DriftMaxSpeed = driftMaxSpeed,
                DriftDrag = driftDrag,
                DashSpeed = dashSpeed,
                OverspeedDeceleration = Mathf.Max(0f, dashSpeed - topSpeed) / Mathf.Max(0.01f, dashRecoverTime),
                MomentumCarry = momentumCarry,
                TurnSpeedPenalty = turnSpeedPenalty,
                AccelCurve = accelCurve,
                BrakeCurve = brakeCurve,
                PivotTurnMultiplier = pivotTurnMultiplier,
                HighSpeedTurnMultiplier = highSpeedTurnMultiplier,
                DriftSteering = driftSteering,
                DriftTurnMultiplier = driftTurnMultiplier,
                DriftAssist = driftAssist
            };
        }

        internal ShipBoostTuning CreateBoostTuning()
        {
            return new ShipBoostTuning
            {
                EnergyMax = energyMax,
                RegenPerSecond = energyRegenPerSecond,
                RegenDelay = regenDelay,
                DrainPerSecond = boostDrainPerSecond,
                HoldDelay = boostHoldDelay,
                BoostMultiplier = boostSpeedMultiplier,
                DashCost = dashCost,
                DashDuration = dashDuration,
                DashCooldown = dashCooldown
            };
        }

        internal event Action Changed;

        private void OnValidate() => Changed?.Invoke();
    }

    /// <summary>Designer intent for a ship's feel; each value is a limit the measured flight should meet.</summary>
    [Serializable]
    internal struct ShipFeelTargets
    {
        [Tooltip("Max seconds from standstill to 90% of top speed.")]
        public float timeToTopSpeed;
        [Tooltip("Max seconds to come to rest after releasing the stick at top speed.")]
        public float stopTime;
        [Tooltip("Max seconds for a 180° turn to settle within 5°.")]
        public float turn180Time;
        [Tooltip("Max overshoot in degrees on a 180° turn.")]
        public float turnOvershoot;
        [Tooltip("Min seconds of continuous boost on a full energy bar.")]
        public float boostDuration;
        [Tooltip("Min extra distance a dash covers compared to cruising for the same time.")]
        public float dashExtraDistance;

        public static ShipFeelTargets Default => new()
        {
            timeToTopSpeed = 1.65f,
            stopTime = 2.1f,
            turn180Time = 1.2f,
            turnOvershoot = 20f,
            boostDuration = 1.5f,
            dashExtraDistance = 1.5f
        };
    }
}
