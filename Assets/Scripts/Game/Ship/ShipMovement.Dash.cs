using System;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Sideways dash: a short burst of strafe speed, away from the ship's facing, paid for from the ship's energy
    /// pool (the same pool shots draw on, see <see cref="ShipShooting"/>).
    /// </summary>
    public partial class ShipMovement
    {
        // While the dash holds, the engines may only claw back this share of the dash speed, so the burst carries.
        private const float k_DashBrakeShare = 0.3f;

        private ShipShooting m_Energy;
        private bool m_DashRequested;
        private Vector2 m_DashMove;
        private float m_DashTimer;
        private int m_LastDashSide = 1;
        private int m_DashForcedSide;

        /// <summary>Raised on the physics step a dash fires. Argument: +1 = to the ship's right, -1 = to its left.</summary>
        public event Action<int> Dashed;

        /// <summary>Energy one dash costs.</summary>
        public float DashEnergyCost => movementProfile != null ? movementProfile.dashEnergyCost : 0f;

        /// <summary>True when the ship can dash and has the energy for one.</summary>
        public bool CanAffordDash => movementProfile != null && movementProfile.dashSpeed > 0f
            && (m_Energy == null || m_Energy.HasEnergy(movementProfile.dashEnergyCost));

        /// <summary>True while a dash's burst is still carrying the ship.</summary>
        public bool IsDashing => m_DashTimer > 0f;

        /// <summary>
        /// Asks for a dash on the next physics step. <paramref name="side"/>: +1 right, -1 left, 0 = lean of
        /// <paramref name="move"/> (stick, world space).
        /// </summary>
        public void RequestDash(Vector2 move, int side = 0)
        {
            m_DashRequested = true;
            m_DashMove = move;
            m_DashForcedSide = side;
        }

        private void ResetDash()
        {
            m_DashRequested = false;
            m_DashTimer = 0f;
        }

        // Runs after the stagger check, so the dash's own velocity change is never read as a hit.
        private void StepDash(PhysicsBody body, float deltaTime)
        {
            m_DashTimer = Mathf.Max(0f, m_DashTimer - deltaTime);

            if (!m_DashRequested)
                return;
            m_DashRequested = false;

            if (m_Health != null && m_Health.IsDead)
                return;
            if (movementProfile.dashSpeed <= 0f)
                return;
            if (m_Energy == null)
            {
                m_Energy = GetComponentInParent<ShipShooting>();
                if (m_Energy == null)
                    m_Energy = transform.root.GetComponentInChildren<ShipShooting>(true);
            }
            if (m_Energy != null && !m_Energy.TrySpendEnergy(movementProfile.dashEnergyCost))
                return;

            int side = m_DashForcedSide != 0
                ? (m_DashForcedSide > 0 ? 1 : -1)
                : DashSide(body.rotation.degrees, m_DashMove, m_LastDashSide);
            m_LastDashSide = side;
            body.linearVelocity += DashRight(body.rotation.degrees) * (side * movementProfile.dashSpeed);
            m_DashTimer = movementProfile.dashDuration;

            if (m_Health != null && movementProfile.dashInvulnerability > 0f)
                m_Health.GrantInvulnerability(movementProfile.dashInvulnerability);

            Dashed?.Invoke(side);
        }

        // While dashing, cap how fast the engines can pull the ship back so the burst isn't braked away in one step.
        private ShipFlightTuning ApplyDash(ShipFlightTuning tuning)
        {
            if (m_DashTimer <= 0f)
                return tuning;
            float limit = movementProfile.dashSpeed * k_DashBrakeShare / Mathf.Max(0.01f, movementProfile.dashDuration);
            tuning.ThrustAuthority = tuning.ThrustAuthority > 0f ? Mathf.Min(tuning.ThrustAuthority, limit) : limit;
            return tuning;
        }

        /// <summary>World-space right of a ship facing <paramref name="rotationDegrees"/>.</summary>
        public static Vector2 DashRight(float rotationDegrees)
        {
            Vector2 forward = ShipFlightModel.Forward(rotationDegrees);
            return new Vector2(forward.y, -forward.x);
        }

        /// <summary>
        /// +1 = right, -1 = left: the side the stick leans towards relative to the ship's facing. A stick that doesn't
        /// lean sideways (neutral, straight ahead or behind) repeats <paramref name="fallbackSide"/>.
        /// </summary>
        internal static int DashSide(float rotationDegrees, Vector2 move, int fallbackSide)
        {
            const float lean = 0.25f;
            float lateral = Vector2.Dot(move, DashRight(rotationDegrees));
            if (lateral > lean)
                return 1;
            if (lateral < -lean)
                return -1;
            return fallbackSide >= 0 ? 1 : -1;
        }
    }
}
