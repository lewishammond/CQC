using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>Reveals the rebuilt JoinMenu with a short, stepped display wipe.</summary>
    public sealed class JoinMenuScreenTransition : MonoBehaviour
    {
        [SerializeField, Min(0.05f)] private float duration = 0.45f;

        private GameObject m_Overlay;
        private JoinMenuWipeGraphic m_Wipe;
        private float m_Elapsed;

        public void BeginReveal()
        {
            EnsureOverlay();
            m_Elapsed = 0f;
            m_Wipe.enabled = true;
            m_Wipe.SetProgress(0f);
        }

        private void Update()
        {
            if (m_Wipe == null || !m_Wipe.enabled)
                return;

            m_Elapsed += Time.unscaledDeltaTime;
            var progress = Mathf.Clamp01(m_Elapsed / duration);
            m_Wipe.SetProgress(progress);
            if (progress >= 1f)
                m_Wipe.enabled = false;
        }

        private void OnDisable()
        {
            if (m_Wipe != null)
                m_Wipe.enabled = false;
        }

        private void OnDestroy()
        {
            if (m_Overlay == null)
                return;

            if (Application.isPlaying)
                Destroy(m_Overlay);
            else
                DestroyImmediate(m_Overlay);
        }

        private void EnsureOverlay()
        {
            if (m_Wipe != null)
                return;

            m_Overlay = new GameObject("JoinMenu Screen Wipe", typeof(RectTransform), typeof(Canvas));
            SceneManager.MoveGameObjectToScene(m_Overlay, gameObject.scene);
            var canvas = m_Overlay.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.overrideSorting = true;
            canvas.sortingOrder = 32000;

            var graphicObject = new GameObject("Stepped Wipe", typeof(RectTransform),
                typeof(CanvasRenderer), typeof(JoinMenuWipeGraphic));
            graphicObject.transform.SetParent(m_Overlay.transform, false);
            var rect = (RectTransform)graphicObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            m_Wipe = graphicObject.GetComponent<JoinMenuWipeGraphic>();
            m_Wipe.raycastTarget = false;
            m_Wipe.enabled = false;
        }
    }
}
