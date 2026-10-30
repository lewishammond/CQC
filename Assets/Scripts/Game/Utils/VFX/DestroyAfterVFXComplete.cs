using System;
using System.Collections;
using CQC.Game.Utils.ObjectPools;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.VFX;

namespace CQC.Game.Utils.VFX
{
    public class DestroyAfterVFXComplete : MonoBehaviour
    {
        [SerializeField] private ReturnToPool pool;
        [SerializeField] private float destroyAfter = 3f;

        [Tooltip("Lights that fade to nothing over the last few seconds instead of popping out when the effect is returned.")]
        [SerializeField] private Light2D[] fadeLights = Array.Empty<Light2D>();
        [Tooltip("Seconds before the effect is returned that the lights start fading.")]
        [SerializeField, Min(0f)] private float lightFadeTime = 0.5f;

        private Coroutine m_DestroyCR;
        private float[] m_LightIntensities;

        private void Awake()
        {
            m_LightIntensities = new float[fadeLights.Length];
            for (int i = 0; i < fadeLights.Length; i++)
                m_LightIntensities[i] = fadeLights[i].intensity;
        }

        private void OnEnable()
        {
            SetLightStrength(1f);
            m_DestroyCR = StartCoroutine(DestroyAfterSeconds(destroyAfter));
        }

        private void OnDisable()
        {
            StopCoroutine(m_DestroyCR);
        }

        private IEnumerator DestroyAfterSeconds(float seconds)
        {
            float fade = Mathf.Min(lightFadeTime, seconds);
            yield return new WaitForSeconds(seconds - fade);

            for (float t = 0f; t < fade; t += Time.deltaTime) {
                float remaining = 1f - t / fade;
                SetLightStrength(remaining * remaining);
                yield return null;
            }

            SetLightStrength(0f);
            pool.Return();
        }

        private void SetLightStrength(float strength)
        {
            for (int i = 0; i < fadeLights.Length; i++)
                fadeLights[i].intensity = m_LightIntensities[i] * strength;
        }
    }
}
