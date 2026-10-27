using CQC.Game.Ship;
using Unity.Cinemachine;
using UnityEngine;

namespace CQC.Game.CameraFraming
{
    /// <summary>
    /// Cinemachine extension for a player's ship camera. After the body has placed the camera on the ship, it pulls
    /// the camera back a little at speed, and pulls back and leans a capped amount toward enemy ships nearby, the
    /// ship that last hit you most of all, so a fight stays in frame without the player's ship leaving the centre.
    /// Tuned through <see cref="ShipCameraFramingSettings"/>.
    /// </summary>
    [AddComponentMenu("Cinemachine/Procedural/Extensions/Ship Camera Framing")]
    [DisallowMultipleComponent]
    public sealed class ShipCameraFraming : CinemachineExtension
    {
        [SerializeField] private ShipCameraFramingSettings settings;

        [System.NonSerialized] private Transform m_Target;
        [System.NonSerialized] private ShipMovement m_Ship;
        [System.NonSerialized] private IShipKinematics m_Kinematics;
        [System.NonSerialized] private ShipHealth m_Health;

        [System.NonSerialized] private ShipMovement m_LastAttacker;
        [System.NonSerialized] private float m_LastAttackTime;

        [System.NonSerialized] private float m_Zoom = 1f;
        [System.NonSerialized] private float m_ZoomVelocity;
        [System.NonSerialized] private Vector2 m_Lean;
        [System.NonSerialized] private Vector2 m_LeanVelocity;

        protected override void OnDestroy()
        {
            SetTarget(null);
            base.OnDestroy();
        }

        protected override void PostPipelineStageCallback(
            CinemachineVirtualCameraBase vcam, CinemachineCore.Stage stage, ref CameraState state, float deltaTime)
        {
            if (stage != CinemachineCore.Stage.Body || settings == null)
                return;

            if (vcam.Follow != m_Target)
                SetTarget(vcam.Follow);

            // An invalid previous state means the camera was told to snap (e.g. respawn): drop all easing.
            bool snap = deltaTime < 0f;
            if (snap)
                ResetSmoothing();

            if (m_Target == null)
                return;

            Vector3 forward = state.RawOrientation * Vector3.forward;
            float distance = Mathf.Max(0.01f, Vector3.Dot(m_Target.position - state.RawPosition, forward));

            // With no live ship (dead, between respawns) the last framing is held so the view doesn't lurch.
            if (m_Ship != null && m_Ship.isActiveAndEnabled)
            {
                Vector2 viewCentre = state.RawPosition + forward * distance;
                float halfHeight = state.Lens.Orthographic
                    ? state.Lens.OrthographicSize
                    : distance * Mathf.Tan(0.5f * state.Lens.FieldOfView * Mathf.Deg2Rad);

                Frame(m_Ship.transform.position, viewCentre, halfHeight, state.Lens.Aspect,
                    out float targetZoom, out Vector2 targetLean);
                Ease(targetZoom, targetLean, snap ? 0f : deltaTime);
            }

            // Pull back along the view axis rather than widening the lens, so perspective holds and presentation
            // lens zooms (match intro) still layer on top.
            state.PositionCorrection += (Vector3)m_Lean;
            if (state.Lens.Orthographic)
                state.Lens.OrthographicSize *= m_Zoom;
            else
                state.PositionCorrection -= forward * (distance * (m_Zoom - 1f));
        }

        private void Frame(Vector2 shipPosition, Vector2 viewCentre, float halfHeight, float aspect,
            out float targetZoom, out Vector2 targetLean)
        {
            float now = Time.time;
            float attackerRecency = m_LastAttacker != null
                ? ShipCameraFramingMath.AttackerRecency(now - m_LastAttackTime, settings.attackerMemory)
                : 0f;

            // Lean toward the weighted middle of the nearby ships, counting our own ship as one, then cap it.
            var ships = ShipRegistry.All;
            Vector2 leanSum = Vector2.zero;
            float leanWeight = 1f;
            for (int i = 0; i < ships.Count; i++)
            {
                var other = ships[i];
                if (other == m_Ship)
                    continue;

                Vector2 offset = (Vector2)other.transform.position - shipPosition;
                float weight = Weight(other, offset.magnitude, attackerRecency, out float leanBoost);
                leanSum += offset * (weight * leanBoost);
                leanWeight += weight * leanBoost;
            }

            targetLean = ShipCameraFramingMath.ClampLean(
                leanSum / leanWeight * settings.leanStrength, settings.maxLean * 2f * halfHeight);

            // Pull back far enough to fit each nearby ship around the leaned view; also never lose our own ship.
            Vector2 centre = viewCentre + targetLean;
            float zoom = ShipCameraFramingMath.SpeedZoom(m_Ship.Speed, m_Kinematics.TopSpeed, settings.speedZoomStart,
                settings.speedZoomFull, settings.speedZoomAmount, settings.speedZoomCurve);
            zoom = Mathf.Max(zoom, ShipCameraFramingMath.FitZoom(shipPosition - centre, settings.edgePadding, halfHeight, aspect));

            for (int i = 0; i < ships.Count; i++)
            {
                var other = ships[i];
                if (other == m_Ship)
                    continue;

                Vector2 position = other.transform.position;
                float weight = Weight(other, (position - shipPosition).magnitude, attackerRecency, out _);
                if (weight <= 0f)
                    continue;

                float fit = ShipCameraFramingMath.FitZoom(position - centre, settings.edgePadding, halfHeight, aspect);
                zoom = Mathf.Max(zoom, Mathf.Lerp(1f, fit, weight));
            }

            targetZoom = Mathf.Clamp(zoom, 1f, settings.maxZoom);
        }

        private float Weight(ShipMovement other, float distance, float attackerRecency, out float leanBoost)
        {
            float radius = settings.nearbyRadius;
            leanBoost = 1f;
            if (other == m_LastAttacker && attackerRecency > 0f)
            {
                radius *= Mathf.Lerp(1f, settings.attackerRadiusScale, attackerRecency);
                leanBoost = Mathf.Lerp(1f, settings.attackerLeanWeight, attackerRecency);
            }

            return ShipCameraFramingMath.RadiusWeight(distance, radius, settings.nearbyFadeDistance);
        }

        private void Ease(float targetZoom, Vector2 targetLean, float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                m_Zoom = targetZoom;
                m_Lean = targetLean;
                return;
            }

            float zoomTime = targetZoom > m_Zoom ? settings.zoomOutTime : settings.zoomInTime;
            m_Zoom = Mathf.SmoothDamp(m_Zoom, targetZoom, ref m_ZoomVelocity, zoomTime, Mathf.Infinity, deltaTime);
            m_Lean = Vector2.SmoothDamp(m_Lean, targetLean, ref m_LeanVelocity, settings.leanTime, Mathf.Infinity, deltaTime);
        }

        private void ResetSmoothing()
        {
            m_ZoomVelocity = 0f;
            m_LeanVelocity = Vector2.zero;
        }

        private void SetTarget(Transform target)
        {
            if (m_Health != null)
                m_Health.Damaged -= OnDamaged;

            m_Target = target;
            m_Ship = target != null ? FindOnShip<ShipMovement>(target.gameObject) : null;
            m_Kinematics = m_Ship;
            m_Health = target != null ? FindOnShip<ShipHealth>(target.gameObject) : null;
            m_LastAttacker = null;

            if (m_Health != null)
                m_Health.Damaged += OnDamaged;
        }

        private void OnDamaged(ShipDamage damage)
        {
            if (damage.Instigator == null)
                return;

            var attacker = FindOnShip<ShipMovement>(damage.Instigator);
            if (attacker == null || attacker == m_Ship)
                return;

            m_LastAttacker = attacker;
            m_LastAttackTime = Time.time;
        }

        private static T FindOnShip<T>(GameObject ship) where T : Component
        {
            var found = ship.GetComponentInParent<T>();
            return found != null ? found : ship.GetComponentInChildren<T>(true);
        }
    }
}
