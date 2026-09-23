using UnityEngine;

namespace CQC.Game.Ship
{
    [CreateAssetMenu(fileName = "Ship Movement", menuName = "CQC/Ship Movement Profile", order = 0)]
    public class ShipMovementProfile : ScriptableObject
    {
        [Header("Rotation")]
        [SerializeField] internal float torqueStrength = 500f;
        [SerializeField, Range(0,1)] internal float dampingPercent = 0.91f;
        [SerializeField] internal float rotationDeadZone = 2f;
        [SerializeField] internal float maxTorque = 500f;
        [SerializeField] internal float maxAngularVelocity = 720f;
        [SerializeField] internal float flightAssistOffTorqueMultiplier = 0.25f;
        [SerializeField] internal float angularVelocityDeadZone = 0.5f;

        [Header("Movement")]
        [SerializeField] internal float thrustStrength = 500f;
        [SerializeField] internal float maxSpeed = 10f;
        [SerializeField] internal float linearDamping = 3f;
        [SerializeField] internal float linearVelocityDeadZone = 0.05f;
        [Tooltip("X is the dot product: -1 = facing away, 0 = perpendicular, 1 = facing the movement input. Y is the thrust multiplier.")]
        [SerializeField] internal AnimationCurve movementAssistCurve = new AnimationCurve(
            new Keyframe(-1f, 0.1f),
            new Keyframe(0f, 0.15f),
            new Keyframe(0.3f, 0.5f),
            new Keyframe(1f, 1f));

        [Header("Flight Assist")]
        [Tooltip("When enabled, the ship removes residual angular velocity when it reaches its target rotation.")]
        [Header("Flight Assist On")]
        [Range(0f, 5f)] [SerializeField] internal float rotationalFlightAssistOnStrength = 1f;
        [Range(0f, 5f)] [SerializeField] internal float linearFlightAssistOnStrength = 3f;

        [Header("Flight Assist Off")]
        [Range(0f, 5f)] [SerializeField] internal float rotationalFlightAssistOffStrength = 0.3f;
        [Range(0f, 5f)] [SerializeField] internal float linearFlightAssistOffStrength = 0.0f;
        
        internal float AngularDamping => torqueStrength * dampingPercent;
        internal float LinearDamping => linearDamping;

        internal float EvaluateThrustMultiplier(float facingDot) => Mathf.Max(0f, movementAssistCurve.Evaluate(facingDot));

        internal ShipFlightTuning CreateTuning(bool flightAssist)
        {
            return new ShipFlightTuning
            {
                TorqueStrength = torqueStrength,
                AngularDamping = AngularDamping,
                RotationDeadZone = rotationDeadZone,
                MaxTorque = maxTorque,
                MaxAngularVelocity = maxAngularVelocity,
                AngularVelocityDeadZone = angularVelocityDeadZone,
                ThrustStrength = thrustStrength,
                MaxSpeed = maxSpeed,
                LinearDamping = LinearDamping,
                LinearVelocityDeadZone = linearVelocityDeadZone,
                RotationalFlightAssistStrength = flightAssist ? rotationalFlightAssistOnStrength : rotationalFlightAssistOffStrength,
                LinearFlightAssistStrength = flightAssist ? linearFlightAssistOnStrength : linearFlightAssistOffStrength
            };
        }
    }
}
