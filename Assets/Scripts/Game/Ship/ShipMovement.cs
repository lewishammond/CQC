using UnityEngine;
using UnityEngine.Serialization;

namespace CQC.Game.Ship
{
    [RequireComponent(typeof(Rigidbody2D))]
    public partial class ShipMovement : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D rb;

        [SerializeField] private ShipMovementProfile movementProfile;
        internal ShipMovementProfile MovementProfile => movementProfile;

        private bool m_FlightAssist;
        public bool FlightAssistOn => m_FlightAssist;

        private float RotationalFlightAssistStrength => m_FlightAssist
            ? movementProfile.rotationalFlightAssistOnStrength
            : movementProfile.rotationalFlightAssistOffStrength;

        private float LinearFlightAssistStrength => m_FlightAssist
            ? movementProfile.linearFlightAssistOnStrength
            : movementProfile.linearFlightAssistOffStrength;

        private void Awake()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
            }

            if (movementProfile == null)
            {
                Debug.LogError($"{nameof(ShipMovement)} on {name} requires a {nameof(ShipMovementProfile)}.", this);
                enabled = false;
                return;
            }

            m_FlightAssist = true;
        }

        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput)
        {
            UpdateRotation(rotationInput);
            UpdateThrust(moveInput);
        }

        private void UpdateThrust(Vector2 input)
        {
            Vector2 desiredDirection = input.sqrMagnitude > 0.0001f ? input.normalized : Vector2.zero;
            float facingDot = 0f;
            float thrustMultiplier = 0f;

            if (input.sqrMagnitude > 0.0001f)
            {
                Vector2 shipDirection = ((Vector2)transform.up).normalized;
                facingDot = Vector2.Dot(shipDirection, desiredDirection);
                thrustMultiplier = Mathf.Max(0f, movementProfile.movementAssistCurve.Evaluate(facingDot));

                rb.AddForce(desiredDirection * (movementProfile.thrustStrength * input.magnitude * thrustMultiplier), ForceMode2D.Force);
            }
            else
            {
                ApplyFlightAssistBrakingToVelocity();
            }

            if (movementProfile.maxSpeed > 0f && rb.linearVelocity.sqrMagnitude > movementProfile.maxSpeed * movementProfile.maxSpeed)
            {
                rb.linearVelocity = rb.linearVelocity.normalized * movementProfile.maxSpeed;
            }

            DebugRecordMovement(desiredDirection, facingDot, thrustMultiplier);
        }

        private void UpdateRotation(Vector2 input)
        {
            // Rigidbody2D.angularVelocity is measured in degrees per second. Keep a
            // bad/old physics value from feeding back into the torque calculation.
            rb.angularVelocity = Mathf.Clamp(rb.angularVelocity, -movementProfile.maxAngularVelocity, movementProfile.maxAngularVelocity);

            // The ship's local up direction is its forward direction. W (Move.y > 0)
            // therefore targets a world rotation of 0 degrees.
            bool hasInput = input.sqrMagnitude > 0.0001f;
            Vector2 desiredDirection = hasInput ? input.normalized : Vector2.zero;
            float rotationError = 0f;

            if (hasInput)
            {
                float desiredRotation = Mathf.Atan2(desiredDirection.y, desiredDirection.x) * Mathf.Rad2Deg - 90f;
                rotationError = Mathf.DeltaAngle(rb.rotation, desiredRotation);

                if (Mathf.Abs(rotationError) > movementProfile.rotationDeadZone)
                {
                    float torque = rotationError * movementProfile.torqueStrength;

                    torque -= rb.angularVelocity * movementProfile.AngularDamping * RotationalFlightAssistStrength;

                    rb.AddTorque(Mathf.Clamp(torque, -movementProfile.maxTorque, movementProfile.maxTorque), ForceMode2D.Force);
                }
                else
                {
                    ApplyFlightAssistBraking();
                }
            }
            else
            {
                ApplyFlightAssistBraking();
            }

            // AddTorque can push past the limit during this physics step, so enforce
            // the cap again before the next step. FA-off still preserves rotation
            // normally; this only prevents runaway values.
            rb.angularVelocity = Mathf.Clamp(rb.angularVelocity, -movementProfile.maxAngularVelocity, movementProfile.maxAngularVelocity);
        }

        public void SetFlightAssist(bool enabled)
        {
            m_FlightAssist = enabled;
        }

        private void ApplyFlightAssistBraking()
        {
            if (Mathf.Abs(rb.angularVelocity) <= movementProfile.angularVelocityDeadZone)
            {
                rb.angularVelocity = 0f;
                DebugRecordRotationalAssist(0f);
                return;
            }

            float assistTorque = Mathf.Clamp(-rb.angularVelocity * movementProfile.AngularDamping * RotationalFlightAssistStrength, -movementProfile.maxTorque, movementProfile.maxTorque);
            rb.AddTorque(assistTorque, ForceMode2D.Force);
            DebugRecordRotationalAssist(assistTorque);
        }

        private void ApplyFlightAssistBrakingToVelocity()
        {
            if (rb.linearVelocity.sqrMagnitude <= movementProfile.linearVelocityDeadZone * movementProfile.linearVelocityDeadZone)
            {
                rb.linearVelocity = Vector2.zero;
                DebugRecordLinearAssist(Vector2.zero);
                return;
            }

            Vector2 assistForce = -rb.linearVelocity * (movementProfile.LinearDamping * LinearFlightAssistStrength);
            rb.AddForce(assistForce, ForceMode2D.Force);
            DebugRecordLinearAssist(assistForce);
        }

        partial void DebugRecordMovement(Vector2 direction, float facingDot, float assistAmount);
        partial void DebugRecordLinearAssist(Vector2 force);
        partial void DebugRecordRotationalAssist(float torque);

    }
}
