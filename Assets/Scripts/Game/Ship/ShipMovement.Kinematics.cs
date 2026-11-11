using UnityEngine;

namespace CQC.Game.Ship
{
    // What other systems (AI pilots, homing, cameras) may read about the ship's motion and handling.
    public partial class ShipMovement : ITrackable, IShipKinematics
    {
        private ShipHealth m_Health;

        // A destroyed ship is gone as far as anyone chasing it is concerned, even before it despawns.
        public bool IsTrackable => this != null && Body.isValid && (m_Health == null || !m_Health.IsDead);
        /// <summary>Hull health 0..1 (1 when the ship has no <see cref="ShipHealth"/>).</summary>
        public float Health01 => m_Health != null ? m_Health.Normalized : 1f;

        public Vector2 Position => Body.isValid ? Body.position : (Vector2)transform.position;

        public float HeadingDegrees => Body.isValid ? Body.rotation.degrees : transform.eulerAngles.z;

        public float AngularVelocity => Body.isValid ? Body.angularVelocity : 0f;

        float IShipKinematics.TopSpeed => TopSpeed;

        public float AccelerationTime => movementProfile != null ? movementProfile.accelTime : 0f;

        public float StopTime => movementProfile != null ? movementProfile.stopTime : 0f;

        public float MaxTurnRate => movementProfile != null ? movementProfile.maxTurnRate : 0f;

        public float TurnSettleTime => movementProfile != null ? movementProfile.turnSettleTime : 0f;

        public float StrafeEfficiency => movementProfile != null ? movementProfile.strafeEfficiency : 0f;

        public float DashSpeed => movementProfile != null ? movementProfile.dashSpeed : 0f;

        public float ReverseEfficiency => movementProfile != null ? movementProfile.reverseEfficiency : 0f;
    }
}
