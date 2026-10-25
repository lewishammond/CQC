using System;
using CQC.Game.ParticleSim;
using CQC.Game.UI.Palette;
using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.AddressableAssets;
using Random = UnityEngine.Random;

namespace CQC.Game.Ship
{
    /// <summary>
    /// A ship's return. Before it appears, rings close in on the arrival point while sparks and a glowing ghost of the hull
    /// rush into it; as it appears, the hull flashes hot and cools with a ring, a light and a camera nudge, then blinks
    /// while spawn protection lasts. Never scales the ship itself, whose collider follows its transform.
    /// Tune it with a <see cref="ShipRespawnJuice"/>.
    /// </summary>
    public sealed class ShipRespawnFx : MonoBehaviour
    {
        private const int RingCount = 4;
        private const int LightCount = 2;
        private const int SortingOrder = 50;

        // Everything here is optional: empty fields fall back to the shared ShipLifecycleFxSettings and the ship's own parts.
        [SerializeField] private ShipLifecycle lifecycle;
        [SerializeField, Tooltip("Leave empty for the shared look.")] private ShipRespawnJuice juice;
        [SerializeField, Tooltip("Hull sprites that flash and blink. Empty = the ship's hull sprite.")]
        private SpriteRenderer[] hull;
        [SerializeField, Tooltip("Particle spawner for the inrushing sparks. Empty = the shared one.")]
        private AssetReferenceGameObject sparkSpawnerPrefab;
        [SerializeField, Tooltip("Empty = the ship's own, added if it has none.")] private CinemachineImpulseSource impulse;
        [SerializeField, Tooltip("Optional; plays the juice's clip.")] private AudioSource audioSource;

        private Color[] m_HullColours;
        private SpriteRenderer m_Ghost;
        private WorldFxPool m_Fx;
        private HullColours m_HullPalette;
        private Spawner.ParticleEmission[] m_Sparks = Array.Empty<Spawner.ParticleEmission>();

        private void Awake()
        {
            if (lifecycle == null)
                lifecycle = GetComponentInParent<ShipLifecycle>();
            ResolveDefaults();

            m_HullColours = new Color[hull != null ? hull.Length : 0];
            for (int i = 0; i < m_HullColours.Length; i++)
                m_HullColours[i] = hull[i] != null ? hull[i].color : Color.white;

            m_HullPalette = new HullColours(hull != null && hull.Length > 0 ? hull[0] : null);
            m_Fx = new WorldFxPool($"{name} Respawn FX", gameObject.scene, RingCount, LightCount, SortingOrder);
        }

        private void ResolveDefaults()
        {
            ShipLifecycleFxGlobalSettings.TryGetSettings(out ShipLifecycleFxSettings shared);
            if (juice == null && shared != null)
                juice = shared.respawnJuice;
            if ((sparkSpawnerPrefab == null || !sparkSpawnerPrefab.RuntimeKeyIsValid()) && shared != null)
                sparkSpawnerPrefab = shared.particleSpawnerPrefab;
            if ((hull == null || hull.Length == 0) && lifecycle != null)
            {
                var found = ShipLifecycleRig.FindHull(lifecycle);
                hull = found != null ? new[] { found } : Array.Empty<SpriteRenderer>();
            }
            if (impulse == null)
                impulse = ShipLifecycleRig.GetOrAddImpulse(gameObject, shared);
        }

        private void OnEnable()
        {
            if (lifecycle == null)
                return;
            lifecycle.RespawnTelegraphed += OnTelegraphed;
            lifecycle.Respawned += OnRespawned;
            lifecycle.Died += OnDied;
        }

        private void OnDisable()
        {
            if (lifecycle == null)
                return;
            lifecycle.RespawnTelegraphed -= OnTelegraphed;
            lifecycle.Respawned -= OnRespawned;
            lifecycle.Died -= OnDied;
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            if (m_Ghost != null)
            {
                DOTween.Kill(m_Ghost);
                Destroy(m_Ghost.gameObject);
            }
            m_Fx?.Dispose();
        }

        private void OnTelegraphed(ShipLifecycle _, RespawnTelegraph telegraph)
        {
            float lead = telegraph.Lead;
            if (juice == null || lead <= 0f)
                return;

            var j = juice;
            Vector2 point = telegraph.Position;
            Color colour = Superficial35PaletteUtility.Get(j.telegraphColour);
            for (int i = 0; i < j.telegraphRings; i++)
            {
                float delay = lead * j.telegraphStagger * i;
                float time = Mathf.Max(0.05f, lead - delay);
                m_Fx.Ring(point, j.telegraphRadius, 0f, j.telegraphStroke, colour * j.glow, time, delay, Ease.InCubic);
            }

            m_Fx.Light(point, colour, j.telegraphLightIntensity, j.telegraphLightRadius, lead, 0.1f, 0f);
            EmitImplosion(j, point, lead, colour);
            ShrinkGhost(j, telegraph, colour);
        }

        // A glowing copy of the hull closes onto the arrival point and lands as the ship appears.
        private void ShrinkGhost(ShipRespawnJuice j, RespawnTelegraph telegraph, Color colour)
        {
            if (hull == null || hull.Length == 0 || hull[0] == null)
                return;

            var source = hull[0];
            if (m_Ghost == null)
            {
                m_Ghost = new GameObject($"{name} Respawn Ghost").AddComponent<SpriteRenderer>();
                UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(m_Ghost.gameObject, gameObject.scene);
                m_Ghost.sortingLayerID = source.sortingLayerID;
                m_Ghost.sortingOrder = source.sortingOrder + 1;
            }

            DOTween.Kill(m_Ghost);
            m_Ghost.sprite = source.sprite;
            var ghost = m_Ghost.transform;
            ghost.SetPositionAndRotation(telegraph.Position, Quaternion.Euler(0f, 0f, telegraph.HeadingDegrees));
            Vector3 size = source.transform.lossyScale;
            ghost.localScale = size * j.ghostScale;

            Color glow = colour * j.glow;
            m_Ghost.color = new Color(glow.r, glow.g, glow.b, 0f);
            m_Ghost.enabled = true;
            DOTween.Sequence().SetId(m_Ghost)
                .Join(ghost.DOScale(size, telegraph.Lead).SetEase(Ease.InCubic))
                .Join(m_Ghost.DOFade(j.ghostAlpha, telegraph.Lead).SetEase(Ease.InQuad))
                .OnComplete(() => m_Ghost.enabled = false);
        }

        // Sparks start on a circle and fly inward so they all arrive as the ship does.
        private void EmitImplosion(ShipRespawnJuice j, Vector2 point, float lead, Color colour)
        {
            if (j.implosionSparks <= 0 || sparkSpawnerPrefab == null || !sparkSpawnerPrefab.RuntimeKeyIsValid())
                return;
            if (m_Sparks.Length < j.implosionSparks)
                m_Sparks = new Spawner.ParticleEmission[Mathf.NextPowerOfTwo(j.implosionSparks)];

            for (int i = 0; i < j.implosionSparks; i++)
            {
                Vector2 direction = Random.insideUnitCircle.normalized;
                float radius = j.telegraphRadius * Random.Range(0.6f, 1.2f);
                m_Sparks[i] = new Spawner.ParticleEmission
                {
                    Position = point + direction * radius,
                    Velocity = -direction * (radius / lead),
                    Lifetime = lead,
                    Size = Random.Range(j.sparkSize.x, j.sparkSize.y),
                    StartColour = m_HullPalette.Pick(colour) * j.glow,
                };
            }

            GlobalParticleEmitter.Instance.EmitParticles(sparkSpawnerPrefab,
                new ReadOnlySpan<Spawner.ParticleEmission>(m_Sparks, 0, j.implosionSparks), useUnmodulatedStartColour: true);
        }

        private void OnRespawned(ShipLifecycle _)
        {
            if (juice == null)
                return;

            var j = juice;
            Vector2 point = transform.position;
            Color colour = Superficial35PaletteUtility.Get(j.warpColour);

            DOTween.Kill(this);
            if (m_Ghost != null)
            {
                DOTween.Kill(m_Ghost);
                m_Ghost.enabled = false;
            }

            // Arrives hot in the warp colour and cools to its own.
            float cool = 0f;
            SetHullTint(colour, 1f);
            DOTween.To(() => cool, v => { cool = v; SetHullTint(colour, 1f - v); }, 1f, j.warpTime)
                .SetEase(Ease.OutCubic).SetId(this);

            m_Fx.Ring(point, 0f, j.warpRingRadius, j.warpRingRadius * 0.1f, colour * j.glow, j.warpRingTime, 0f, Ease.OutCubic);
            m_Fx.Light(point, colour, j.warpLightIntensity, j.warpLightRadius, 0.02f, j.warpLightTime, 0f);
            if (impulse != null && j.warpImpulse > 0f)
                impulse.GenerateImpulseWithVelocity(Random.insideUnitCircle.normalized * j.warpImpulse);
            if (audioSource != null && j.warpClip != null)
                audioSource.PlayOneShot(j.warpClip);

            Blink(j, lifecycle.Health != null ? lifecycle.Health.InvulnerableFor : 0f);
        }

        // The hull blinks for as long as it can't be hurt.
        private void Blink(ShipRespawnJuice j, float duration)
        {
            if (duration <= 0f || m_HullColours.Length == 0)
                return;

            int step = -1;
            DOVirtual.Float(0f, duration * j.blinkRate, duration, v =>
                {
                    int next = (int)v;
                    if (next == step)
                        return;
                    step = next;
                    SetHullAlpha(step % 2 == 0 ? j.blinkAlpha : 1f);
                })
                .SetId(this)
                .OnComplete(() => SetHullAlpha(1f));
        }

        private void OnDied(ShipLifecycle _, ShipDamage __)
        {
            DOTween.Kill(this);
            SetHullAlpha(1f);
        }

        // Blends each hull sprite from its own colour towards tint by amount, keeping its alpha.
        private void SetHullTint(Color tint, float amount)
        {
            for (int i = 0; i < m_HullColours.Length; i++)
            {
                if (hull[i] == null)
                    continue;
                Color own = m_HullColours[i];
                Color colour = Color.Lerp(own, tint, amount);
                colour.a = hull[i].color.a;
                hull[i].color = colour;
            }
        }

        private void SetHullAlpha(float share)
        {
            for (int i = 0; i < m_HullColours.Length; i++)
            {
                if (hull[i] == null)
                    continue;
                Color colour = hull[i].color;
                colour.a = m_HullColours[i].a * share;
                hull[i].color = colour;
            }
        }
    }
}
