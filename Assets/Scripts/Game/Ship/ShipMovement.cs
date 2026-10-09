using System;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    [RequireComponent(typeof(PhysicsPose))]
    public partial class ShipMovement : MonoBehaviour
    {
        [SerializeField] private PhysicsPose pose;

        [SerializeField] private ShipMovementProfile movementProfile;
        internal ShipMovementProfile MovementProfile => movementProfile;

        private bool m_FlightAssist;
        public bool FlightAssistOn => m_FlightAssist;

        private Vector2 m_RotationInput;
        private Vector2 m_MoveInput;
        private Vector2 m_SmoothedMove;
        private bool m_BoostHeld;
        private ShipBoostMachine m_Boost;
        private Engine[] m_Engines;

        // Impact stagger: a hit shows up as the body's velocity differing from what the engines asked for last step.
        private const float k_ImpactThreshold = 2.5f;
        private const float k_ImpactSpinThreshold = 30f;
        private Vector2 m_ExpectedVelocity;
        private float m_ExpectedAngularVelocity;
        private bool m_WasKicked;
        private bool m_HasExpectedVelocity;
        private float m_StaggerTimer;

        /// <summary>0 = engines at full strength, 1 = just knocked by a hit.</summary>
        public float Stagger01 => movementProfile != null && movementProfile.impactStagger > 0f
            ? Mathf.Clamp01(m_StaggerTimer / movementProfile.impactStagger)
            : 0f;

        /// <summary>Raised on the frame a dash starts.</summary>
        public event Action Dashed;
        /// <summary>Raised when a held boost starts or stops.</summary>
        public event Action<bool> BoostChanged;

        public float Energy01 => movementProfile != null ? m_Boost.Energy01(movementProfile.CreateBoostTuning()) : 0f;
        public bool IsBoosting => m_Boost.IsBoosting;
        public bool IsDashing => m_Boost.IsDashing;
        public float Speed => Body.isValid ? Body.linearVelocity.magnitude : 0f;

        internal PhysicsBody Body => pose != null ? pose.body : default;

        /// <summary>World centre of mass: the point the ship actually translates and rotates about.</summary>
        public Vector2 CenterOfMass => WorldCenterOfMass(Body);

        internal static Vector2 WorldCenterOfMass(PhysicsBody body)
        {
            if (!body.isValid)
                return Vector2.zero;
            float radians = body.rotation.degrees * Mathf.Deg2Rad;
            float sin = Mathf.Sin(radians), cos = Mathf.Cos(radians);
            Vector2 local = body.localCenterOfMass;
            return body.position + new Vector2(local.x * cos - local.y * sin, local.x * sin + local.y * cos);
        }

        private void Awake()
        {
            if (pose == null)
            {
                pose = GetComponent<PhysicsPose>();
            }

            if (movementProfile == null)
            {
                Debug.LogError($"{nameof(ShipMovement)} on {name} requires a {nameof(ShipMovementProfile)}.", this);
                enabled = false;
                return;
            }

            m_FlightAssist = true;
            m_Boost = ShipBoostMachine.Create(movementProfile.CreateBoostTuning());
            m_Engines = GetComponentsInChildren<Engine>(true);
        }

        /// <summary>Queues the input that the next physics step applies to the ship. Call once per fixed update.</summary>
        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput) => UpdateMovement(rotationInput, moveInput, false);

        /// <inheritdoc cref="UpdateMovement(Vector2, Vector2)"/>
        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput, bool boostHeld)
        {
            m_RotationInput = rotationInput;
            m_MoveInput = moveInput;
            m_BoostHeld = boostHeld;
            float deltaTime = Time.fixedDeltaTime;
            if (movementProfile != null)
                m_SmoothedMove = ShipFlightModel.SmoothMoveInput(m_SmoothedMove, moveInput, movementProfile.inputWindUp, deltaTime);
            StepBoost(deltaTime);
            ShipPhysicsSystem.Submit(this);
        }

        public void SetFlightAssist(bool enabled)
        {
            m_FlightAssist = enabled;
        }

        /// <summary>Swaps the handling profile at runtime (tuning harness, ship-swap pickups).</summary>
        public void SetMovementProfile(ShipMovementProfile profile)
        {
            if (profile == null)
                return;
            movementProfile = profile;
            enabled = true;
            ResetBoost();
            SubscribeToProfile();
            ApplyPresence();
        }

        /// <summary>Refills energy, cancels any dash or boost and clears stick wind-up (respawns, harness resets).</summary>
        public void ResetBoost()
        {
            m_SmoothedMove = Vector2.zero;
            m_HasExpectedVelocity = false;
            m_WasKicked = false;
            m_StaggerTimer = 0f;
            if (movementProfile != null)
                m_Boost = ShipBoostMachine.Create(movementProfile.CreateBoostTuning());
        }

        private void StepBoost(float deltaTime)
        {
            PhysicsBody body = Body;
            Vector2 dashDirection = ShipFlightModel.HasInput(m_MoveInput)
                ? m_MoveInput
                : body.isValid ? ShipFlightModel.Forward(body.rotation.degrees) : Vector2.up;

            bool wasBoosting = m_Boost.IsBoosting;
            ShipBoostEvents events = m_Boost.Step(m_BoostHeld, dashDirection, movementProfile.CreateBoostTuning(), deltaTime);

            if (events.DashStarted)
                Dashed?.Invoke();
            if (m_Boost.IsBoosting != wasBoosting)
                BoostChanged?.Invoke(m_Boost.IsBoosting);
        }

        internal bool TryCreateFlightRequest(out ShipFlightRequest request)
        {
            request = default;
            PhysicsBody body = Body;
            if (movementProfile == null || !body.isValid)
                return false;

            UpdateStagger(body, Time.fixedDeltaTime);

            var input = new ShipFlightInput
            {
                Rotation = m_RotationInput,
                Move = m_SmoothedMove,
                BoostMultiplier = m_Boost.SpeedMultiplier(movementProfile.CreateBoostTuning()),
                DashActive = m_Boost.IsDashing,
                DashDirection = m_Boost.DashDirection,
                Stagger01 = Stagger01
            };

            if (ShipFlightModel.HasInput(m_SmoothedMove))
            {
                input.FacingDot = Vector2.Dot(ShipFlightModel.Forward(body.rotation.degrees), m_SmoothedMove.normalized);
                input.ThrustMultiplier = ShipFlightModel.FacingEfficiency(
                    input.FacingDot, movementProfile.strafeEfficiency, movementProfile.reverseEfficiency);
            }

            request = new ShipFlightRequest
            {
                Body = body,
                Input = input,
                Tuning = movementProfile.CreateTuning(m_FlightAssist),
                DeltaTime = Time.fixedDeltaTime
            };
            return true;
        }

        private void UpdateStagger(PhysicsBody body, float deltaTime)
        {
            m_StaggerTimer = Mathf.Max(0f, m_StaggerTimer - deltaTime);
            if (!m_HasExpectedVelocity)
                return;

            bool knocked = (body.linearVelocity - m_ExpectedVelocity).sqrMagnitude > k_ImpactThreshold * k_ImpactThreshold;
            float spinKick = body.angularVelocity - m_ExpectedAngularVelocity;
            bool spun = Mathf.Abs(spinKick) > k_ImpactSpinThreshold;
            bool wasKicked = m_WasKicked;
            m_WasKicked = knocked || spun;

            // Only a fresh hit counts: scraping along a wall nudges the hull every step and must not keep the engines
            // weakened or wind the spin up.
            if (!m_WasKicked || wasKicked)
                return;

            m_StaggerTimer = movementProfile.impactStagger;

            // Exaggerate the spin the physics gave the hull (same direction, so it still reads as the real hit);
            // the aim then has to wrestle the nose back with weakened engines.
            if (spun && movementProfile.impactSpin > 1f)
                body.angularVelocity = m_ExpectedAngularVelocity + spinKick * movementProfile.impactSpin;
        }

        internal void RecordFlight(in ShipFlightInput input, in ShipFlightCommand command)
        {
            m_ExpectedVelocity = command.LinearVelocity;
            m_ExpectedAngularVelocity = command.AngularVelocity;
            m_HasExpectedVelocity = true;
            DriveEngines(input, command);
            DebugRecordRotationalAssist(command.RotationalAssistTorque);
            DebugRecordLinearAssist(command.LinearAssistForce);
            DebugRecordMovement(command.MoveDirection, input.FacingDot, input.ThrustMultiplier);
        }

        private void DriveEngines(in ShipFlightInput input, in ShipFlightCommand command)
        {
            if (m_Engines == null || m_Engines.Length == 0)
                return;

            // Flames show thrust out of the main nozzle: full on boost/dash, fading as thrust turns sideways.
            PhysicsBody body = Body;
            float forwardDot = body.isValid ? Vector2.Dot(command.MoveDirection, ShipFlightModel.Forward(body.rotation.degrees)) : 1f;
            float throttle = input.DashActive || input.BoostMultiplier > 1f
                ? 1f
                : command.Thrust01 * Mathf.Clamp01(forwardDot + 0.25f);

            foreach (Engine engine in m_Engines)
            {
                if (engine != null)
                    engine.SetThrottle(throttle);
            }
        }

        partial void DebugRecordMovement(Vector2 direction, float facingDot, float assistAmount);
        partial void DebugRecordLinearAssist(Vector2 force);
        partial void DebugRecordRotationalAssist(float torque);

    }
}
