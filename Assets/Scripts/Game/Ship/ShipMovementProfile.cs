using System;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// How a ship flies. Every stat is in units/second, seconds or degrees, so the same numbers feel the same
    /// on any hull regardless of mass (mass only matters when ships collide).
    /// Edit through the custom inspector: feel sliders up top, live response graphs, raw stats below.
    /// </summary>
    [CreateAssetMenu(fileName = "Ship Movement", menuName = "CQC/Ship/Movement Profile", order = -977)]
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

        [Header("Dash")]
        [Tooltip("Sideways speed (u/s) a dash adds on top of the ship's current velocity. 0 = this ship cannot dash.")]
        [SerializeField, Min(0f)] internal float dashSpeed = 14f;
        [Tooltip("Seconds the engines hold the dash before flight handling takes back over.")]
        [SerializeField, Range(0.05f, 0.6f)] internal float dashDuration = 0.2f;
        [Tooltip("Seconds the ship ignores damage after dashing.")]
        [SerializeField, Range(0f, 0.6f)] internal float dashInvulnerability;
        [Tooltip("Energy one dash costs, from the same pool shots use (see the weapon's Energy settings).")]
        [SerializeField, Min(0f)] internal float dashEnergyCost = 45f;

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

        public static ShipFeelTargets Default => new()
        {
            timeToTopSpeed = 1.65f,
            stopTime = 2.1f,
            turn180Time = 1.2f,
            turnOvershoot = 20f
        };
    }
}
