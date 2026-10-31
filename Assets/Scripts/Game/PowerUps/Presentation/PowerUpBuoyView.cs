using DG.Tweening;
using Shapes;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.PowerUps.Presentation
{
    /// <summary>
    /// The buoy-ring hologram look for a power-up spawner: the hologram quad (CQC/PowerUp/Hologram) flickers while
    /// ready, smashes off like an old TV when collected, sits as a faint frame with a countdown arc while recharging,
    /// and switches back on when ready. Tunables live on <see cref="PowerUpJuice"/>.
    /// </summary>
    public sealed class PowerUpBuoyView : MonoBehaviour, IPowerUpSpawnerView
    {
        [NoAutoStaticsCleanup] private static readonly int s_IconId = Shader.PropertyToID("_IconTex");
        [NoAutoStaticsCleanup] private static readonly int s_TintId = Shader.PropertyToID("_Tint");
        [NoAutoStaticsCleanup] private static readonly int s_EmissionId = Shader.PropertyToID("_Emission");
        [NoAutoStaticsCleanup] private static readonly int s_PowerOnId = Shader.PropertyToID("_PowerOn");
        [NoAutoStaticsCleanup] private static readonly int s_GlitchId = Shader.PropertyToID("_Glitch");
        [NoAutoStaticsCleanup] private static readonly int s_FlashId = Shader.PropertyToID("_Flash");
        [NoAutoStaticsCleanup] private static readonly int s_DimId = Shader.PropertyToID("_Dim");
        [NoAutoStaticsCleanup] private static readonly int s_IconAlphaId = Shader.PropertyToID("_IconAlpha");

        [SerializeField] private PowerUpJuice juice;
        [SerializeField, Tooltip("Quad with the CQC/PowerUp/Hologram material.")]
        private Renderer hologram;
        [SerializeField, Tooltip("Shapes Disc (Arc) that fills while recharging.")]
        private Disc countdownArc;
        [SerializeField, Tooltip("Shapes Disc (Ring) that bursts outward on collect.")]
        private Disc shockwave;

        private MaterialPropertyBlock m_Block;
        private Sequence m_Sequence;
        private Color m_Tint = Color.white;
        private float m_PowerOn = 1f;
        private float m_Glitch;
        private float m_Flash;
        private float m_Emission;
        private float m_Dim = 1f;
        private float m_IconAlpha = 1f;
        private float m_ArcFade;
        private bool m_Ready = true;
        private float m_NextBlip;
        private bool m_Dirty = true;

        private void Awake()
        {
            m_Block = new MaterialPropertyBlock();
            m_Emission = juice.idleEmission;
            countdownArc.Type = DiscType.Arc;
            countdownArc.enabled = false;
            shockwave.Type = DiscType.Ring;
            shockwave.enabled = false;
        }

        public void Configure(Sprite icon, Color tint)
        {
            m_Tint = tint;
            hologram.GetPropertyBlock(m_Block);
            if (icon != null)
                m_Block.SetTexture(s_IconId, icon.texture);
            hologram.SetPropertyBlock(m_Block);
            m_Dirty = true;
        }

        public void ShowReady(bool instant)
        {
            m_Sequence?.Kill();
            m_Ready = true;
            m_NextBlip = Time.unscaledTime + juice.idleBlipInterval;
            if (instant)
            {
                SetLook(power: 1f, glitch: 0f, flash: 0f, emission: juice.idleEmission, dim: 1f, iconAlpha: 1f);
                m_ArcFade = 0f;
                countdownArc.enabled = false;
                return;
            }

            SetLook(power: 0f, glitch: 0f, flash: 1f, emission: juice.idleEmission, dim: 1f, iconAlpha: 1f);
            m_Sequence = NewSequence()
                .Append(Tween(() => m_PowerOn, v => m_PowerOn = v, 1f, juice.switchOnDuration).SetEase(Ease.OutCubic))
                .Join(Tween(() => m_ArcFade, v => m_ArcFade = v, 0f, juice.switchOnDuration))
                .Insert(juice.switchOnDuration * 0.5f, Tween(() => m_Flash, v => m_Flash = v, 0f, juice.respawnFlashDuration).SetEase(Ease.OutCubic))
                .OnComplete(() => countdownArc.enabled = false);
        }

        public void PlayCollected(Vector2 shipPosition)
        {
            m_Sequence?.Kill();
            m_Ready = false;
            SetLook(power: 1f, glitch: 1f, flash: 1f, emission: juice.smashEmission, dim: 1f, iconAlpha: 1f);

            shockwave.enabled = true;
            shockwave.Radius = juice.shockwaveStartRadius;
            shockwave.Thickness = juice.shockwaveThickness;
            shockwave.Color = Emissive(m_Tint, juice.shockwaveEmission, 1f);

            float burst = juice.smashBurstDuration;
            m_Sequence = NewSequence()
                .Insert(burst, Tween(() => m_PowerOn, v => m_PowerOn = v, 0f, juice.switchOffDuration).SetEase(Ease.InCubic))
                .Insert(0f, Tween(() => shockwave.Radius, v => shockwave.Radius = v, juice.shockwaveEndRadius, juice.shockwaveDuration).SetEase(Ease.OutCubic))
                .Insert(0f, Tween(() => shockwave.Thickness, v => shockwave.Thickness = v, 0f, juice.shockwaveDuration).SetEase(Ease.InQuad))
                .AppendCallback(EnterRecharging)
                .Append(Tween(() => m_Dim, v => m_Dim = v, juice.rechargeFrameAlpha, 0.25f))
                .Join(Tween(() => m_ArcFade, v => m_ArcFade = v, 1f, 0.25f));
        }

        public void SetRecharge01(float t)
        {
            float end = Mathf.PI * 0.5f;
            countdownArc.AngRadiansStart = end - Mathf.Clamp01(t) * Mathf.PI * 2f;
            countdownArc.AngRadiansEnd = end;
        }

        private void EnterRecharging()
        {
            shockwave.enabled = false;
            SetLook(power: 1f, glitch: 0f, flash: 0f, emission: juice.rechargeEmission, dim: 0f, iconAlpha: 0f);
            countdownArc.enabled = true;
            countdownArc.Radius = juice.arcRadius;
            countdownArc.Thickness = juice.arcThickness;
            m_ArcFade = 0f;
            SetRecharge01(0f);
        }

        private void Update()
        {
            if (m_Ready && juice.idleBlipInterval > 0f && Time.unscaledTime >= m_NextBlip && (m_Sequence == null || !m_Sequence.IsActive()))
            {
                m_NextBlip = Time.unscaledTime + juice.idleBlipInterval * Random.Range(0.7f, 1.3f);
                m_Sequence = NewSequence()
                    .Append(Tween(() => m_Glitch, v => m_Glitch = v, juice.idleBlipGlitch, juice.idleBlipDuration * 0.3f))
                    .Append(Tween(() => m_Glitch, v => m_Glitch = v, 0f, juice.idleBlipDuration * 0.7f));
            }
        }

        private void LateUpdate()
        {
            if (countdownArc.enabled)
                countdownArc.Color = Emissive(m_Tint, juice.arcEmission, juice.arcAlpha * m_ArcFade);
            if (!m_Dirty)
                return;

            m_Dirty = false;
            hologram.GetPropertyBlock(m_Block);
            m_Block.SetColor(s_TintId, m_Tint);
            m_Block.SetFloat(s_EmissionId, m_Emission);
            m_Block.SetFloat(s_PowerOnId, m_PowerOn);
            m_Block.SetFloat(s_GlitchId, m_Glitch);
            m_Block.SetFloat(s_FlashId, m_Flash);
            m_Block.SetFloat(s_DimId, m_Dim);
            m_Block.SetFloat(s_IconAlphaId, m_IconAlpha);
            hologram.SetPropertyBlock(m_Block);
        }

        private void SetLook(float power, float glitch, float flash, float emission, float dim, float iconAlpha)
        {
            m_PowerOn = power;
            m_Glitch = glitch;
            m_Flash = flash;
            m_Emission = emission;
            m_Dim = dim;
            m_IconAlpha = iconAlpha;
            m_Dirty = true;
        }

        private Sequence NewSequence() => DOTween.Sequence().SetUpdate(true).SetLink(gameObject).OnUpdate(MarkDirty);

        private void MarkDirty() => m_Dirty = true;

        private static Tweener Tween(DG.Tweening.Core.DOGetter<float> get, DG.Tweening.Core.DOSetter<float> set, float to, float duration) =>
            DOTween.To(get, set, to, duration);

        private static Color Emissive(Color swatch, float emission, float alpha) =>
            new(swatch.r * emission, swatch.g * emission, swatch.b * emission, alpha);
    }
}
