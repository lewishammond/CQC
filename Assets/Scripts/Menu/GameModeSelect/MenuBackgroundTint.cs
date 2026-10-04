using System;
using CQC.Game.UI.Palette;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Re-colours the animated UI_Background shader toward a theme colour, e.g. the highlighted game mode's.
    /// The shader ignores vertex colour, so this works on a per-instance copy of the Graphic's material.
    /// Pass a Superficial35Palette swatch: the shader treats these inputs as emission, far brighter than their
    /// values suggest, so each layer takes the swatch at a low intensity.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Menu Background Tint")]
    [RequireComponent(typeof(Graphic))]
    public sealed class MenuBackgroundTint : MonoBehaviour
    {
        [Serializable]
        private struct Channel
        {
            [Tooltip("Colour property on the background material.")] public string property;
            [Tooltip("Emission intensity of the theme swatch on this layer.")] public float brightness;
        }

        [SerializeField] private Channel[] channels = {
            new() { property = "_BackColor1", brightness = 0.03f },
            new() { property = "_BackColor2", brightness = 0.1f },
            new() { property = "_GradientColor1", brightness = 0.02f },
            new() { property = "_GradientColor2", brightness = 0.02f },
            new() { property = "_GradientColor3", brightness = 0.085f },
            new() { property = "_GradientColor4", brightness = 0.085f },
            new() { property = "_MaskColor1", brightness = 0.02f },
            new() { property = "_MaskColor2", brightness = 0.055f },
        };
        [SerializeField, Min(0f)] private float fadeDuration = 0.4f;
        [SerializeField, Tooltip("Apply the theme below on Awake, for screens nothing else themes.")]
        private bool applyOnAwake;
        [SerializeField, Tooltip("Superficial35 swatch used when Apply On Awake is set.")]
        private Color awakeTheme = Superficial35Palette.Cyan;
        [SerializeField] private Ease ease = Ease.OutCubic;

        private Graphic m_Graphic;
        private Material m_Material;
        private int[] m_Ids;
        private Color m_Current;
        private Tween m_Tween;
        private Vector4 m_BaseMaskSpeed;
        private float m_BaseMaskRotation;

        private static readonly int s_MaskSpeed = Shader.PropertyToID("_MaskSpeed");
        private static readonly int s_MaskRotation = Shader.PropertyToID("_MaskRotation");

        private void Awake()
        {
            if (EnsureMaterial() && applyOnAwake)
                Apply(awakeTheme);
        }

        // Lazy so another object's OnEnable can set a theme before this Awake runs.
        private bool EnsureMaterial()
        {
            if (m_Material != null)
                return true;
            m_Graphic = GetComponent<Graphic>();
            if (m_Graphic.material == null || m_Graphic.material == Graphic.defaultGraphicMaterial)
                return false;
            m_Material = new Material(m_Graphic.material) { name = m_Graphic.material.name + " (Tinted)" };
            m_Graphic.material = m_Material;
            m_Ids = new int[channels.Length];
            for (int i = 0; i < channels.Length; i++)
                m_Ids[i] = Shader.PropertyToID(channels[i].property);
            if (m_Material.HasProperty(s_MaskSpeed))
                m_BaseMaskSpeed = m_Material.GetVector(s_MaskSpeed);
            if (m_Material.HasProperty(s_MaskRotation))
                m_BaseMaskRotation = m_Material.GetFloat(s_MaskRotation);
            return true;
        }

        private void OnDestroy()
        {
            m_Tween?.Kill();
            if (m_Material != null)
                Destroy(m_Material);
        }

        /// <summary>
        /// Gives this instance its own take on the moving squares, so several backgrounds on screen at once (one per
        /// player) don't animate in lockstep: the scroll direction turns a quarter per step and the pattern rotates.
        /// </summary>
        public void SetVariation(int index)
        {
            if (!EnsureMaterial())
                return;
            float turn = index * 90f * Mathf.Deg2Rad;
            float cos = Mathf.Cos(turn), sin = Mathf.Sin(turn);
            var speed = m_BaseMaskSpeed;
            var rotated = new Vector4(speed.x * cos - speed.y * sin, speed.x * sin + speed.y * cos, speed.z, speed.w);
            if (m_Material.HasProperty(s_MaskSpeed))
                m_Material.SetVector(s_MaskSpeed, rotated);
            if (m_Material.HasProperty(s_MaskRotation))
                m_Material.SetFloat(s_MaskRotation, m_BaseMaskRotation + index * 90f);
        }

        /// <summary>Fades the background toward <paramref name="theme"/>; <paramref name="animate"/> false snaps.</summary>
        public void SetTheme(Color theme, bool animate)
        {
            if (!EnsureMaterial())
                return;
            m_Tween?.Kill();
            if (!animate || fadeDuration <= 0f) {
                Apply(theme);
                return;
            }
            var from = m_Current;
            m_Tween = DOVirtual.Float(0f, 1f, fadeDuration, t => Apply(Color.Lerp(from, theme, t)))
                .SetEase(ease).SetUpdate(true).SetLink(gameObject);
        }

        private void Apply(Color theme)
        {
            m_Current = theme;
            for (int i = 0; i < m_Ids.Length; i++) {
                var c = theme * channels[i].brightness;
                c.a = 1f;
                m_Material.SetColor(m_Ids[i], c);
            }
        }
    }
}
