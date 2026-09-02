using UnityEngine;

namespace CQC.Game.Fracture
{
    [DisallowMultipleComponent]
    internal sealed class RuntimeFractureFragment : MonoBehaviour
    {
        private Sprite m_RuntimeSprite;
        private Texture2D m_RuntimeTexture;
        private SpriteRenderer m_SpriteRenderer;
        private float m_InitialAlpha;
        private float m_DespawnLifetime;
        private float m_DespawnElapsed;
        private bool m_IsDespawning;

        private void Awake()
        {
            m_SpriteRenderer = GetComponent<SpriteRenderer>();
        }

        public void SetAssets(Sprite sprite, Texture2D texture)
        {
            m_RuntimeSprite = sprite;
            m_RuntimeTexture = texture;
        }

        public void DespawnAfter(float lifetime)
        {
            if (m_SpriteRenderer == null)
                m_SpriteRenderer = GetComponent<SpriteRenderer>();

            m_InitialAlpha = m_SpriteRenderer != null
                ? m_SpriteRenderer.color.a
                : 0f;
            m_DespawnLifetime = Mathf.Max(0f, lifetime);
            m_DespawnElapsed = 0f;
            m_IsDespawning = true;

            if (m_DespawnLifetime > 0f)
                return;

            SetAlpha(0f);
            Destroy(gameObject);
        }

        private void Update()
        {
            if (!m_IsDespawning)
                return;

            m_DespawnElapsed += Time.deltaTime;
            float normalizedLifetime = Mathf.Clamp01(
                m_DespawnElapsed / m_DespawnLifetime);
            SetAlpha(Mathf.Lerp(m_InitialAlpha, 0f, normalizedLifetime));

            if (normalizedLifetime < 1f)
                return;

            m_IsDespawning = false;
            // Unity defers Destroy until the end of the frame, so the fragment
            // is guaranteed to reach exactly zero alpha before it is removed.
            SetAlpha(0f);
            Destroy(gameObject);
        }

        private void SetAlpha(float alpha)
        {
            if (m_SpriteRenderer == null)
                return;

            Color color = m_SpriteRenderer.color;
            color.a = alpha;
            m_SpriteRenderer.color = color;
        }

        private void OnDestroy()
        {
            if (m_RuntimeSprite != null)
                Destroy(m_RuntimeSprite);

            if (m_RuntimeTexture != null)
                Destroy(m_RuntimeTexture);
        }
    }
}
