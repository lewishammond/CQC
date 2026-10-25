using System;
using CQC.Game.Lifecycle;
using CQC.Game.ParticleSim;
using CQC.Game.UI.Palette;
using CQC.Game.Utils.ObjectPools;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Random = UnityEngine.Random;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A ship's death, played on <see cref="ShipLifecycle.Died"/>: the hull flickers, swells and shudders while a chain of
    /// blasts rips through it, then bursts with rings, a flash of light, a spray of debris and a camera kick exactly when
    /// the lifecycle hides the hull. The hull breaks into glowing chunks that tumble away, blasts keep popping on them,
    /// and embers drift where the ship was, so it's clear the ship blew up rather than vanished. Never touches time; the match never slows down. Tune it with a <see cref="ShipDeathJuice"/>.
    /// </summary>
    public sealed class ShipDeathFx : MonoBehaviour, IRespawnable
    {
        private const int RingCount = 2;
        private const int LightCount = 1;
        private const int SortingOrder = 50;

        // Everything here is optional: empty fields fall back to the shared ShipLifecycleFxSettings and the ship's own parts.
        [SerializeField] private ShipLifecycle lifecycle;
        [SerializeField, Tooltip("Leave empty for the shared look.")] private ShipDeathJuice juice;
        [SerializeField, Tooltip("Hull sprites that flicker and break apart. Empty = the ship's hull sprite.")]
        private SpriteRenderer[] hull;
        [SerializeField, Tooltip("Pooled blast for the chain and the burst. Empty = the shared one.")]
        private AssetReferenceGameObject explosionPrefab;
        [SerializeField, Tooltip("Particle spawner for debris and embers. Empty = the shared one.")]
        private AssetReferenceGameObject debrisSpawnerPrefab;
        [SerializeField, Tooltip("Empty = the ship's own, added if it has none.")] private CinemachineImpulseSource impulse;
        [SerializeField, Tooltip("Optional; plays the juice's clips.")] private AudioSource audioSource;

        private Color[] m_HullColours;
        private Transform m_Visuals;
        private Vector3 m_VisualsScale;
        private Vector3 m_VisualsPosition;
        private WorldFxPool m_Fx;
        private GameObjectPool m_Explosions;
        private Spawner.ParticleEmission[] m_Debris = Array.Empty<Spawner.ParticleEmission>();
        private WreckShards m_Wreck;
        private HullColours m_HullPalette;

        private void Awake()
        {
            if (lifecycle == null)
                lifecycle = GetComponentInParent<ShipLifecycle>();
            ResolveDefaults();

            m_HullColours = new Color[hull != null ? hull.Length : 0];
            for (int i = 0; i < m_HullColours.Length; i++)
                m_HullColours[i] = hull[i] != null ? hull[i].color : Color.white;

            m_Visuals = lifecycle != null && lifecycle.Activation != null ? lifecycle.Activation.VisualsRoot : transform;
            m_VisualsScale = m_Visuals.localScale;
            m_VisualsPosition = m_Visuals.localPosition;
            m_Fx = new WorldFxPool($"{name} Death FX", gameObject.scene, RingCount, LightCount, SortingOrder);
            if (juice != null && hull != null && hull.Length > 0)
                m_Wreck = new WreckShards($"{name} Wreck", gameObject.scene, hull[0], juice.shardGrid);
            m_HullPalette = new HullColours(hull != null && hull.Length > 0 ? hull[0] : null);
        }

        private void ResolveDefaults()
        {
            ShipLifecycleFxGlobalSettings.TryGetSettings(out ShipLifecycleFxSettings shared);
            if (juice == null && shared != null)
                juice = shared.deathJuice;
            if (!IsSet(explosionPrefab) && shared != null)
                explosionPrefab = shared.explosionPrefab;
            if (!IsSet(debrisSpawnerPrefab) && shared != null)
                debrisSpawnerPrefab = shared.particleSpawnerPrefab;
            if ((hull == null || hull.Length == 0) && lifecycle != null)
            {
                var found = ShipLifecycleRig.FindHull(lifecycle);
                hull = found != null ? new[] { found } : Array.Empty<SpriteRenderer>();
            }
            if (impulse == null)
                impulse = ShipLifecycleRig.GetOrAddImpulse(gameObject, shared);
        }

        private static bool IsSet(AssetReferenceGameObject reference) => reference != null && reference.RuntimeKeyIsValid();

        private void LateUpdate() => m_Wreck?.Tick(Time.deltaTime);

        private void OnEnable()
        {
            if (lifecycle != null)
                lifecycle.Died += OnDied;
        }

        private void OnDisable()
        {
            if (lifecycle != null)
                lifecycle.Died -= OnDied;
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            DOTween.Kill(m_Fx);
            m_Fx?.Dispose();
            m_Wreck?.Dispose();
        }

        private void OnDied(ShipLifecycle _, ShipDamage fatalHit)
        {
            if (juice == null)
                return;

            var j = juice;
            float burstAt = lifecycle.HideHullAfter;
            Vector2 centre = transform.position;

            GoCritical(j, burstAt);
            ChainExplosions(j, centre, burstAt);
            Kick(j.criticalImpulse);
            Play(j.criticalClip);

            // The blasts belong to the wreck's spot, so a quick respawn ends the hull tweens but not these.
            DOVirtual.DelayedCall(burstAt, () => Burst(j, centre, fatalHit.Direction), ignoreTimeScale: false).SetId(m_Fx);
        }

        // The hull flickers hot, swells and shudders until it bursts.
        private void GoCritical(ShipDeathJuice j, float duration)
        {
            if (duration <= 0f)
                return;

            int step = -1;
            DOVirtual.Float(0f, duration * j.flickerRate, duration, v =>
            {
                int next = (int)v;
                if (next == step || j.criticalColours == null || j.criticalColours.Length == 0)
                    return;
                step = next;
                SetHullColour(Superficial35PaletteUtility.Get(j.criticalColours[step % j.criticalColours.Length]));
            }).SetId(this);

            m_Visuals.DOScale(m_VisualsScale * j.swellScale, duration).SetEase(Ease.InCubic).SetId(this);
            m_Visuals.DOShakePosition(duration, j.shudder, j.shudderVibrato, 90f, false, false).SetId(this);
        }

        private void ChainExplosions(ShipDeathJuice j, Vector2 centre, float duration)
        {
            if (j.chainCount <= 0)
                return;

            float gap = duration / j.chainCount;
            for (int i = 0; i < j.chainCount; i++)
            {
                float delay = Mathf.Max(0f, gap * i + Random.Range(-0.5f, 0.5f) * gap * j.chainJitter);
                Vector2 point = centre + Random.insideUnitCircle * j.chainRadius;
                DOVirtual.DelayedCall(delay, () => Explode(point), ignoreTimeScale: false).SetId(m_Fx);
            }
        }

        private void Burst(ShipDeathJuice j, Vector2 centre, Vector2 push)
        {
            Explode(centre);
            for (int i = 0; i < j.burstExplosions; i++)
            {
                float angle = (i + Random.value * 0.5f) / j.burstExplosions * Mathf.PI * 2f;
                Explode(centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * j.burstRadius * Random.Range(0.5f, 1f));
            }

            Color ring = Superficial35PaletteUtility.Get(j.ringColour) * j.glow;
            Color second = Superficial35PaletteUtility.Get(j.secondRingColour) * j.glow;
            m_Fx.Ring(centre, j.ringRadius * 0.1f, j.ringRadius, j.ringRadius * j.ringStroke, ring, j.ringTime, 0f, Ease.OutCubic);
            m_Fx.Ring(centre, 0f, j.ringRadius * 0.6f, j.ringRadius * j.ringStroke * 0.5f, second, j.ringTime * 0.8f,
                j.secondRingDelay, Ease.OutQuart);
            m_Fx.Light(centre, Superficial35PaletteUtility.Get(j.ringColour), j.lightIntensity, j.lightRadius, 0.03f, j.lightTime, 0f);

            EmitDebris(j, centre, push);
            if (m_Wreck != null && hull[0] != null)
                m_Wreck.Burst(hull[0].transform, push, j);
            Aftermath(j, centre);
            Kick(j.burstImpulse);
            Play(j.burstClip);
        }

        // Blasts keep popping on the tumbling chunks and embers linger, so the kill reads after the flash.
        private void Aftermath(ShipDeathJuice j, Vector2 centre)
        {
            for (int i = 0; i < j.secondaryBlasts; i++)
            {
                float delay = Random.Range(0.1f, 1f) * j.secondaryWindow;
                DOVirtual.DelayedCall(delay, () =>
                {
                    bool onChunk = m_Wreck != null && m_Wreck.IsFlying && m_Wreck.Count > 0;
                    Explode(onChunk ? m_Wreck.PositionOf(Random.Range(0, m_Wreck.Count)) : centre + Random.insideUnitCircle * j.burstRadius);
                }, ignoreTimeScale: false).SetId(m_Fx);
            }

            EmitEmbers(j, centre);
        }

        private void EmitEmbers(ShipDeathJuice j, Vector2 centre)
        {
            if (j.emberCount <= 0 || debrisSpawnerPrefab == null || !debrisSpawnerPrefab.RuntimeKeyIsValid())
                return;
            if (m_Debris.Length < j.emberCount)
                m_Debris = new Spawner.ParticleEmission[Mathf.NextPowerOfTwo(j.emberCount)];

            int colours = j.emberColours != null ? j.emberColours.Length : 0;
            for (int i = 0; i < j.emberCount; i++)
            {
                Color colour = m_HullPalette.Pick(colours > 0 ? Superficial35PaletteUtility.Get(j.emberColours[i % colours]) : Color.gray);
                m_Debris[i] = new Spawner.ParticleEmission
                {
                    Position = centre + Random.insideUnitCircle * j.burstRadius,
                    Velocity = Random.insideUnitCircle * Random.Range(j.emberSpeed.x, j.emberSpeed.y),
                    Lifetime = Random.Range(j.emberLifetime.x, j.emberLifetime.y),
                    Size = Random.Range(j.emberSize.x, j.emberSize.y),
                    StartColour = colour,
                };
            }

            GlobalParticleEmitter.Instance.EmitParticles(debrisSpawnerPrefab,
                new ReadOnlySpan<Spawner.ParticleEmission>(m_Debris, 0, j.emberCount), useUnmodulatedStartColour: true);
        }

        private void EmitDebris(ShipDeathJuice j, Vector2 centre, Vector2 push)
        {
            if (j.debrisCount <= 0 || debrisSpawnerPrefab == null || !debrisSpawnerPrefab.RuntimeKeyIsValid())
                return;
            if (m_Debris.Length < j.debrisCount)
                m_Debris = new Spawner.ParticleEmission[Mathf.NextPowerOfTwo(j.debrisCount)];

            Vector2 bias = push.sqrMagnitude > 1e-6f ? push.normalized * j.debrisPushBias : Vector2.zero;
            int colours = j.debrisColours != null ? j.debrisColours.Length : 0;
            for (int i = 0; i < j.debrisCount; i++)
            {
                Vector2 direction = (Random.insideUnitCircle.normalized + bias).normalized;
                Color colour = m_HullPalette.Pick(colours > 0 ? Superficial35PaletteUtility.Get(j.debrisColours[i % colours]) : Color.white);
                m_Debris[i] = new Spawner.ParticleEmission
                {
                    Position = centre + Random.insideUnitCircle * 0.3f,
                    Velocity = direction * Random.Range(j.debrisSpeed.x, j.debrisSpeed.y),
                    Lifetime = Random.Range(j.debrisLifetime.x, j.debrisLifetime.y),
                    Size = Random.Range(j.debrisSize.x, j.debrisSize.y),
                    StartColour = colour * j.glow,
                };
            }

            GlobalParticleEmitter.Instance.EmitParticles(debrisSpawnerPrefab,
                new ReadOnlySpan<Spawner.ParticleEmission>(m_Debris, 0, j.debrisCount), useUnmodulatedStartColour: true);
        }

        private void Explode(Vector2 point)
        {
            if (explosionPrefab == null || !explosionPrefab.RuntimeKeyIsValid())
                return;
            m_Explosions ??= PrefabPoolManager.Instance.GetPool(explosionPrefab);
            m_Explosions.Pool.Get(out GameObject explosion);
            explosion.transform.SetPositionAndRotation(point, Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
        }

        private void Kick(float force)
        {
            if (impulse != null && force > 0f)
                impulse.GenerateImpulseWithVelocity(Random.insideUnitCircle.normalized * force);
        }

        private void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        private void SetHullColour(Color colour)
        {
            for (int i = 0; i < m_HullColours.Length; i++)
            {
                if (hull[i] != null)
                    hull[i].color = new Color(colour.r, colour.g, colour.b, m_HullColours[i].a);
            }
        }

        void IRespawnable.OnDied()
        {
        }

        // Runs before Respawned, so the respawn effects start from the untouched hull.
        void IRespawnable.OnRespawned()
        {
            DOTween.Kill(this);
            for (int i = 0; i < m_HullColours.Length; i++)
            {
                if (hull[i] != null)
                    hull[i].color = m_HullColours[i];
            }
            m_Visuals.localScale = m_VisualsScale;
            m_Visuals.localPosition = m_VisualsPosition;
        }
    }
}
