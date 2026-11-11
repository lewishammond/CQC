using CQC.Game.Lifecycle;
using CQC.Game.Physics;
using CQC.Game.Settings;
using CQC.Game.UI.Palette;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Makes a hull hit land: the hull flashes hot, its sprite is kicked along the shot and pops, light flares where the
    /// shot struck, the ship is shoved a little and nearby cameras jolt. Played on <see cref="ShipHealth.Damaged"/> for
    /// shots and splash only; shield hits are left to <see cref="ShipShieldFx"/>. Never touches time.
    /// Tune it with a <see cref="ShipHitJuice"/>.
    /// </summary>
    public sealed class ShipHitFx : MonoBehaviour, IRespawnable
    {
        private const int LightCount = 2;
        private const int SortingOrder = 40;

        // Everything here is optional: empty fields fall back to the shared ShipLifecycleFxSettings and the ship's own parts.
        [SerializeField] private ShipLifecycle lifecycle;
        [SerializeField, Tooltip("Leave empty for the shared look.")] private ShipHitJuice juice;
        [SerializeField, Tooltip("Hull sprite that flashes. Empty = the ship's hull sprite.")] private SpriteRenderer hull;
        [SerializeField, Tooltip("Empty = the ship's own, added if it has none.")] private CinemachineImpulseSource impulse;

        private ShipHealth m_Health;
        private ImpactReceiver m_Receiver;
        private Transform m_Visuals;
        private Vector3 m_VisualsScale;
        private Vector3 m_VisualsPosition;
        private Color m_HullColour;
        private WorldFxPool m_Fx;
        private float m_NextShake;

        private void Awake()
        {
            if (lifecycle == null)
                lifecycle = GetComponentInParent<ShipLifecycle>();
            ShipLifecycleFxGlobalSettings.TryGetSettings(out ShipLifecycleFxSettings shared);
            if (juice == null && shared != null)
                juice = shared.hitJuice;
            if (hull == null && lifecycle != null)
                hull = ShipLifecycleRig.FindHull(lifecycle);
            if (impulse == null)
                impulse = ShipLifecycleRig.GetOrAddImpulse(gameObject, shared);

            m_Health = lifecycle != null && lifecycle.Health != null ? lifecycle.Health : GetComponentInChildren<ShipHealth>(true);
            m_Receiver = GetComponentInChildren<ImpactReceiver>(true);
            m_Visuals = lifecycle != null && lifecycle.Activation != null ? lifecycle.Activation.VisualsRoot : transform;
            m_VisualsScale = m_Visuals.localScale;
            m_VisualsPosition = m_Visuals.localPosition;
            m_HullColour = hull != null ? hull.color : Color.white;
            m_Fx = new WorldFxPool($"{name} Hit FX", gameObject.scene, 0, LightCount, SortingOrder);
        }

        private void OnEnable()
        {
            if (m_Health != null)
                m_Health.Damaged += OnDamaged;
        }

        private void OnDisable()
        {
            if (m_Health != null)
                m_Health.Damaged -= OnDamaged;
            ResetLook();
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            m_Fx?.Dispose();
        }

        private void OnDamaged(ShipDamage hit)
        {
            if (juice == null || hit.Fatal || (lifecycle != null && !lifecycle.IsAlive))
                return;
            if (hit.Source != ImpactSource.Bullet && hit.Source != ImpactSource.Explosion)
                return;

            var j = juice;
            float scale = Mathf.Lerp(j.minScale, 1f, Mathf.Clamp01(hit.Amount / j.fullDamage));
            Vector2 direction = hit.Direction.sqrMagnitude > 1e-4f ? hit.Direction.normalized : Random.insideUnitCircle.normalized;

            ResetLook();
            Flash(j, hit.Critical);
            Kick(j, direction, scale);
            m_Fx.Light(hit.Point, Superficial35PaletteUtility.Get(j.lightColour), j.lightIntensity * scale, j.lightRadius,
                j.lightRise, j.lightFall, 0f);
            Shove(j, direction, scale);
            Jolt(j, direction, scale);
        }

        private void Flash(ShipHitJuice j, bool critical)
        {
            if (hull == null)
                return;
            hull.color = Superficial35PaletteUtility.Get(critical ? j.criticalFlashColour : j.flashColour);
            hull.DOColor(m_HullColour, j.flashFade).SetDelay(j.flashHold).SetEase(Ease.OutQuad).SetId(this);
        }

        private void Kick(ShipHitJuice j, Vector2 direction, float scale)
        {
            Transform parent = m_Visuals.parent;
            Vector3 local = parent != null ? parent.InverseTransformVector(direction) : (Vector3)direction;
            if (j.kickDistance > 0f)
                m_Visuals.DOPunchPosition(local * (j.kickDistance * scale), j.kickTime, 1, 0f).SetId(this);
            if (j.kickScale > 0f)
                m_Visuals.DOPunchScale(m_VisualsScale * (j.kickScale * scale), j.kickTime, 1, 0f).SetId(this);
        }

        private void Shove(ShipHitJuice j, Vector2 direction, float scale)
        {
            if (j.shoveSpeed <= 0f || m_Receiver == null)
                return;
            var body = m_Receiver.Body;
            if (body.isValid)
                body.linearVelocity += direction * (j.shoveSpeed * scale);
        }

        private void Jolt(ShipHitJuice j, Vector2 direction, float scale)
        {
            if (impulse == null || Time.time < m_NextShake)
                return;
            float force = Mathf.Min(j.shake * scale, j.maxShake) * AccessibilitySettings.Shake;
            if (force <= 0f)
                return;
            m_NextShake = Time.time + j.shakeCooldown;
            impulse.GenerateImpulseWithVelocity(direction * force);
        }

        private void ResetLook()
        {
            DOTween.Kill(this);
            if (m_Visuals != null)
            {
                m_Visuals.localScale = m_VisualsScale;
                m_Visuals.localPosition = m_VisualsPosition;
            }
            if (hull != null)
                hull.color = m_HullColour;
        }

        // Death drives the hull from here on; hand it back untouched.
        void IRespawnable.OnDied() => ResetLook();

        void IRespawnable.OnRespawned() => ResetLook();
    }
}
