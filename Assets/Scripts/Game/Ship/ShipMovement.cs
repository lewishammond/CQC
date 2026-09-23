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

        internal PhysicsBody Body => pose != null ? pose.body : default;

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
        }

        /// <summary>Queues the input that the next physics step applies to the ship.</summary>
        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput)
        {
            m_RotationInput = rotationInput;
            m_MoveInput = moveInput;
            ShipPhysicsSystem.Submit(this);
        }

        public void SetFlightAssist(bool enabled)
        {
            m_FlightAssist = enabled;
        }

        internal bool TryCreateFlightRequest(out ShipFlightRequest request)
        {
            request = default;
            PhysicsBody body = Body;
            if (movementProfile == null || !body.isValid)
                return false;

            var input = new ShipFlightInput
            {
                Rotation = m_RotationInput,
                Move = m_MoveInput
            };

            if (ShipFlightModel.HasInput(m_MoveInput))
            {
                input.FacingDot = Vector2.Dot(ShipFlightModel.Forward(body.rotation.degrees), m_MoveInput.normalized);
                input.ThrustMultiplier = movementProfile.EvaluateThrustMultiplier(input.FacingDot);
            }

            request = new ShipFlightRequest
            {
                Body = body,
                Input = input,
                Tuning = movementProfile.CreateTuning(m_FlightAssist)
            };
            return true;
        }

        internal void RecordFlight(in ShipFlightInput input, in ShipFlightCommand command)
        {
            DebugRecordRotationalAssist(command.RotationalAssistTorque);
            DebugRecordLinearAssist(command.LinearAssistForce);
            DebugRecordMovement(command.MoveDirection, input.FacingDot, input.ThrustMultiplier);
        }

        partial void DebugRecordMovement(Vector2 direction, float facingDot, float assistAmount);
        partial void DebugRecordLinearAssist(Vector2 force);
        partial void DebugRecordRotationalAssist(float torque);

    }
}
