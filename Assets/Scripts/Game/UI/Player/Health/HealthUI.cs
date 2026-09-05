using System;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player.Health
{
    public class HealthUI : MonoBehaviour
    {
        [SerializeField, ColorUsage(true, true)] public Color disabledColour = Superficial35Palette.Gray;
        [SerializeField, ColorUsage(true, true)] public Color enabledColour = Superficial35Palette.Red;

        [SerializeField] private Image[] healthImages;

        [SerializeField, Range(0f, 1f)] private float testHealth;
        [SerializeField, Range(0f, 1f)] private float criticalHealthThreshold = 0.25f;
        [SerializeField, Min(0f)] private float criticalFlashMinFrequency = 1f;
        [SerializeField, Min(0f)] private float criticalFlashMaxFrequency = 6f;
        [SerializeField, Range(0f, 1f)] private float criticalFlashLowEnabledBlend = 0.15f;
        [SerializeField, Range(0f, 1f)] private float criticalFlashHighRedBlend = 0.15f;

        private int m_TotalImages;

        private void OnEnable()
        {
            UpdateToHealth01(testHealth);
        }

        private void OnValidate()
        {
            UpdateToHealth01(testHealth);
        }

        private void Update()
        {
            if (testHealth <= criticalHealthThreshold)
            {
                UpdateToHealth01(testHealth);
            }
        }

        private void UpdateToHealth01(float health)
        {
            if (healthImages == null)
            {
                return;
            }

            m_TotalImages = healthImages.Length;
            health = Mathf.Clamp01(health);
            testHealth = health;
            int imagesEnabled = Mathf.CeilToInt(m_TotalImages * health);
            Color activeColour = GetActiveColour(health);

            for (int i = 0; i < m_TotalImages; i++)
            {
                if (healthImages[i] != null)
                {
                    healthImages[i].color = i < imagesEnabled ? activeColour : disabledColour;
                }
            }
        }

        private Color GetActiveColour(float health)
        {
            if (!Application.isPlaying || health > criticalHealthThreshold)
            {
                return enabledColour;
            }

            float criticality = Mathf.InverseLerp(criticalHealthThreshold, 0f, health);
            float frequency = Mathf.Lerp(criticalFlashMinFrequency, criticalFlashMaxFrequency, criticality);
            float pulse = Mathf.PingPong(Time.unscaledTime * frequency, 1f);

            Color lowColour = Color.Lerp(disabledColour, enabledColour, criticalFlashLowEnabledBlend);
            Color highColour = Color.Lerp(enabledColour, Color.red, criticalFlashHighRedBlend);
            return Color.Lerp(lowColour, highColour, pulse);
        }
    }
}
