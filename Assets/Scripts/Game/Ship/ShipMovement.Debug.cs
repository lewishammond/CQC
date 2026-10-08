using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    public partial class ShipMovement
    {
        [Header("Movement Debug")]
        [SerializeField] private bool drawMovementDebug = true;
        [SerializeField] private float debugVectorLength = 2f;
        [SerializeField] private bool drawFlightAssistDebug = true;
        [SerializeField] private float debugAssistVectorScale = 0.1f;

        private Vector2 debugMovementDirection;
        private float debugFacingDot;
        private float debugAssistAmount;
        private Vector2 debugLinearAssistForce;
        private float debugRotationalAssistTorque;

        partial void DebugRecordMovement(Vector2 direction, float facingDot, float assistAmount)
        {
            debugMovementDirection = direction;
            debugFacingDot = facingDot;
            debugAssistAmount = assistAmount;
            debugLinearAssistForce = Vector2.zero;
        }

        partial void DebugRecordLinearAssist(Vector2 force)
        {
            debugLinearAssistForce = force;
        }

        partial void DebugRecordRotationalAssist(float torque)
        {
            debugRotationalAssistTorque = torque;
        }

        private void OnDrawGizmosSelected()
        {
            if (!Debug.isDebugBuild || (!drawMovementDebug && !drawFlightAssistDebug))
            {
                return;
            }

            Vector3 origin = transform.position;

            if (drawMovementDebug)
            {
                Vector3 facingVector = transform.up.normalized * debugVectorLength;
                Vector3 movementVector = (Vector3)debugMovementDirection * debugVectorLength;
                Vector3 assistVector = movementVector * debugAssistAmount;

                Gizmos.color = Superficial35Palette.Green;
                Gizmos.DrawLine(origin, origin + facingVector);
                Gizmos.DrawSphere(origin + facingVector, 0.06f);

                Gizmos.color = Superficial35Palette.Blue;
                Gizmos.DrawLine(origin, origin + movementVector);
                Gizmos.DrawSphere(origin + movementVector, 0.06f);

                Gizmos.color = Superficial35Palette.Yellow;
                Gizmos.DrawLine(origin, origin + assistVector);
                Gizmos.DrawSphere(origin + assistVector, 0.08f);
            }

            if (drawFlightAssistDebug)
            {
                Gizmos.color = Superficial35Palette.Cyan;
                Vector2 linearVelocity = Body.isValid ? Body.linearVelocity : Vector2.zero;
                Gizmos.DrawLine(origin, origin + (Vector3)linearVelocity * debugAssistVectorScale);

                Gizmos.color = Superficial35Palette.Magenta;
                Gizmos.DrawLine(origin, origin + (Vector3)debugLinearAssistForce * debugAssistVectorScale);

                Gizmos.color = Superficial35Palette.Orange;
                Gizmos.DrawLine(origin, origin + transform.up.normalized * (debugRotationalAssistTorque * debugAssistVectorScale));
            }

#if UNITY_EDITOR
            UnityEditor.Handles.color = Superficial35Palette.White;
            UnityEditor.Handles.Label(
                origin + Vector3.up * (debugVectorLength + 0.25f),
                $"Facing dot: {debugFacingDot:0.00}\nAssist: {debugAssistAmount:0.00}x\n" +
                $"FA: {(m_FlightAssist ? "On" : "Off")}\n" +
                $"Speed: {(Body.isValid ? Body.linearVelocity.magnitude : 0f):0.00}  Angular: {(Body.isValid ? Body.angularVelocity : 0f):0.00}");
#endif
        }
    }
}
