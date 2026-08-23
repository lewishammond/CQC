using UnityEngine;

namespace Game.Ship
{
    [RequireComponent(typeof(Rigidbody2D))]
    public class ShipMovement : MonoBehaviour
    {
        [SerializeField] private Rigidbody2D rb;

        [Header("Rotation")]
        [SerializeField] private float torqueStrength = 10f;
        [SerializeField] private float damping = 5f;
        [SerializeField] private float rotationDeadZone = 1f;
        [SerializeField] private float maxTorque = 100f;
        [SerializeField] private float maxAngularVelocity = 360f;
        [SerializeField] private float flightAssistOffTorqueMultiplier = 0.25f;
        [SerializeField] private float angularVelocityDeadZone = 0.5f;

        [Header("Movement")]
        [SerializeField] private float thrustStrength = 10f;
        [SerializeField] private float maxSpeed = 25f;
        [SerializeField] private float linearDamping = 3f;
        [SerializeField] private float linearVelocityDeadZone = 0.05f;
        [Tooltip("X is the dot product: -1 = facing away, 0 = perpendicular, 1 = facing the movement input. Y is the thrust multiplier.")]
        [SerializeField] private AnimationCurve movementAssistCurve = new AnimationCurve(
            new Keyframe(-1f, 0.1f),
            new Keyframe(1f, 1f));

        [Header("Movement Debug")]
        [SerializeField] private bool drawMovementDebug = true;
        [SerializeField] private float debugVectorLength = 2f;

        [Header("Flight Assist")]
        [Tooltip("When enabled, the ship removes residual angular velocity when it reaches its target rotation.")]
        [SerializeField] private bool flightAssist = true;
        [Min(0f)]
        [SerializeField] private float rotationalFlightAssistStrength = 1f;
        [Min(0f)]
        [SerializeField] private float linearFlightAssistStrength = 1f;

        private Vector2 debugMovementDirection;
        private float debugFacingDot;
        private float debugAssistAmount;

        private void Awake()
        {
            if (rb == null)
            {
                rb = GetComponent<Rigidbody2D>();
            }
        }

        public void UpdateMovement(Vector2 rotationInput, Vector2 moveInput)
        {
            UpdateRotation(rotationInput);
            UpdateThrust(moveInput);
        }

        private void UpdateThrust(Vector2 input)
        {
            debugMovementDirection = input.sqrMagnitude > 0.0001f ? input.normalized : Vector2.zero;
            debugFacingDot = 0f;
            debugAssistAmount = 0f;

            if (input.sqrMagnitude > 0.0001f)
            {
                Vector2 desiredDirection = debugMovementDirection;
                Vector2 shipDirection = ((Vector2)transform.up).normalized;
                float facingDot = Vector2.Dot(shipDirection, desiredDirection);
                float thrustMultiplier = Mathf.Max(0f, movementAssistCurve.Evaluate(facingDot));

                debugFacingDot = facingDot;
                debugAssistAmount = thrustMultiplier;

                rb.AddForce(desiredDirection * (thrustStrength * input.magnitude * thrustMultiplier), ForceMode2D.Force);
            }
            else if (flightAssist)
            {
                ApplyFlightAssistBrakingToVelocity();
            }

            if (maxSpeed > 0f && rb.linearVelocity.sqrMagnitude > maxSpeed * maxSpeed)
            {
                rb.linearVelocity = rb.linearVelocity.normalized * maxSpeed;
            }
        }

        private void UpdateRotation(Vector2 input)
        {
            // Rigidbody2D.angularVelocity is measured in degrees per second. Keep a
            // bad/old physics value from feeding back into the torque calculation.
            rb.angularVelocity = Mathf.Clamp(rb.angularVelocity, -maxAngularVelocity, maxAngularVelocity);

            // The ship's local up direction is its forward direction. W (Move.y > 0)
            // therefore targets a world rotation of 0 degrees.
            bool hasInput = input.sqrMagnitude > 0.0001f;
            Vector2 desiredDirection = hasInput ? input.normalized : Vector2.zero;
            float rotationError = 0f;

            if (hasInput)
            {
                float desiredRotation = Mathf.Atan2(desiredDirection.y, desiredDirection.x) * Mathf.Rad2Deg - 90f;
                rotationError = Mathf.DeltaAngle(rb.rotation, desiredRotation);

                if (Mathf.Abs(rotationError) > rotationDeadZone)
                {
                    float torque = rotationError * torqueStrength;

                    // FA-on brakes the spin as the ship approaches its target. FA-off
                    // deliberately applies no counter-torque, preserving inertial rotation.
                    if (flightAssist)
                    {
                        torque -= rb.angularVelocity * damping * rotationalFlightAssistStrength;
                    }
                    else
                    {
                        // FA-off does not brake inertial rotation. Use a gentler
                        // steering torque so the ship does not repeatedly overshoot
                        // the stick direction and appear to wobble.
                        torque *= flightAssistOffTorqueMultiplier;
                    }

                    rb.AddTorque(Mathf.Clamp(torque, -maxTorque, maxTorque), ForceMode2D.Force);
                }
                else if (flightAssist)
                {
                    // Settle any remaining rotation once aligned. FA-off intentionally does nothing.
                    ApplyFlightAssistBraking();
                }
            }
            else if (flightAssist)
            {
                // With no steering input, FA-on stops rotation; FA-off leaves it inertial.
                ApplyFlightAssistBraking();
            }

            // AddTorque can push past the limit during this physics step, so enforce
            // the cap again before the next step. FA-off still preserves rotation
            // normally; this only prevents runaway values.
            rb.angularVelocity = Mathf.Clamp(rb.angularVelocity, -maxAngularVelocity, maxAngularVelocity);
        }

        public void SetFlightAssist(bool enabled)
        {
            flightAssist = enabled;
        }

        private void ApplyFlightAssistBraking()
        {
            if (Mathf.Abs(rb.angularVelocity) <= angularVelocityDeadZone)
            {
                rb.angularVelocity = 0f;
                return;
            }

            rb.AddTorque(Mathf.Clamp(-rb.angularVelocity * damping * rotationalFlightAssistStrength, -maxTorque, maxTorque), ForceMode2D.Force);
        }

        private void ApplyFlightAssistBrakingToVelocity()
        {
            if (rb.linearVelocity.sqrMagnitude <= linearVelocityDeadZone * linearVelocityDeadZone)
            {
                rb.linearVelocity = Vector2.zero;
                return;
            }

            rb.AddForce(-rb.linearVelocity * (linearDamping * linearFlightAssistStrength), ForceMode2D.Force);
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawMovementDebug)
            {
                return;
            }

            Vector3 origin = transform.position;
            Vector3 facingVector = transform.up.normalized * debugVectorLength;
            Vector3 movementVector = (Vector3)debugMovementDirection * debugVectorLength;
            Vector3 assistVector = movementVector * debugAssistAmount;

            Gizmos.color = Color.green;
            Gizmos.DrawLine(origin, origin + facingVector);
            Gizmos.DrawSphere(origin + facingVector, 0.06f);

            Gizmos.color = Color.blue;
            Gizmos.DrawLine(origin, origin + movementVector);
            Gizmos.DrawSphere(origin + movementVector, 0.06f);

            Gizmos.color = Color.yellow;
            Gizmos.DrawLine(origin, origin + assistVector);
            Gizmos.DrawSphere(origin + assistVector, 0.08f);

#if UNITY_EDITOR
            UnityEditor.Handles.color = Color.white;
            UnityEditor.Handles.Label(
                origin + Vector3.up * (debugVectorLength + 0.25f),
                $"Facing dot: {debugFacingDot:0.00}\nAssist: {debugAssistAmount:0.00}x");
#endif
        }

    }
}
