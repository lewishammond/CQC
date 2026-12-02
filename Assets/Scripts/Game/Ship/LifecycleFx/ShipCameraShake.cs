using CQC.Game.Settings;
using Unity.Cinemachine;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Shakes only this ship's pilot's view: hits on the ship jolt it, and shots it lands tap it. Bots and ships without a
    /// player view never shake anyone. Uses its own impulse source on the pilot's private channel (see
    /// <c>SplitscreenCamera.ShakeChannel</c>), so the ship's shared death/blast shake is untouched. Never touches time.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShipCameraShake : MonoBehaviour
    {
        private CinemachineImpulseSource m_Impulse;
        private int m_Channel;
        private float m_NextShake;

        /// <summary>The shake for the ship <paramref name="shipPart"/> belongs to, added on first use; null if it isn't a ship.</summary>
        public static ShipCameraShake Of(GameObject shipPart)
        {
            if (shipPart == null)
                return null;
            var lifecycle = shipPart.GetComponentInParent<ShipLifecycle>();
            if (lifecycle == null)
                return null;
            return lifecycle.TryGetComponent(out ShipCameraShake shake) ? shake : lifecycle.gameObject.AddComponent<ShipCameraShake>();
        }

        /// <summary>The pilot's private impulse channel; 0 = no player view.</summary>
        public void SetViewChannel(int channel)
        {
            m_Channel = channel;
            if (m_Impulse != null)
                m_Impulse.ImpulseDefinition.ImpulseChannel = channel;
        }

        /// <summary>
        /// Jolts the pilot's view along <paramref name="direction"/> by <paramref name="force"/> (scaled by the Screen Shake
        /// setting). Calls inside <paramref name="cooldown"/> seconds of the last one are dropped so rapid fire doesn't stack.
        /// </summary>
        public void Shake(Vector2 direction, float force, float cooldown)
        {
            if (m_Channel == 0 || Time.time < m_NextShake)
                return;
            force *= AccessibilitySettings.Shake;
            if (force <= 0f)
                return;
            m_NextShake = Time.time + cooldown;
            if (direction.sqrMagnitude < 1e-6f)
                direction = Random.insideUnitCircle;
            EnsureImpulse().GenerateImpulseAtPositionWithVelocity(transform.position, direction.normalized * force);
        }

        // A child object so the ship's own (shared channel) impulse source stays the one ShipLifecycleRig finds.
        private CinemachineImpulseSource EnsureImpulse()
        {
            if (m_Impulse != null)
                return m_Impulse;

            var holder = new GameObject("View Shake");
            holder.transform.SetParent(transform, false);
            m_Impulse = holder.AddComponent<CinemachineImpulseSource>();
            var definition = m_Impulse.ImpulseDefinition;
            definition.ImpulseChannel = m_Channel;
            definition.ImpulseShape = CinemachineImpulseDefinition.ImpulseShapes.Bump;
            definition.ImpulseType = CinemachineImpulseDefinition.ImpulseTypes.Dissipating;
            definition.ImpulseDuration = 0.2f;
            // Shakes are aimed by channel, not distance; the pilot's camera may lag a little behind the ship.
            definition.DissipationDistance = 100f;
            return m_Impulse;
        }
    }
}
