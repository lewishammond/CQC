using UnityEngine;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>Flashes a JoinUI child graphic while its player has a lost input device.</summary>
    [RequireComponent(typeof(CanvasGroup))]
    public sealed class PlayerJoinDisconnectedGraphic : MonoBehaviour
    {
        [Tooltip("Seconds between visible and hidden phases while the device is disconnected.")]
        [SerializeField, Min(0.05f)] private float flashInterval = 0.4f;

        private PlayerJoinUI m_JoinUi;
        private CanvasGroup m_CanvasGroup;
        private float m_DisconnectedAt;
        private bool m_IsDisconnected;
#if UNITY_EDITOR
        private bool m_InspectorPreviewActive;
#endif

        private void OnEnable()
        {
            m_CanvasGroup = GetComponent<CanvasGroup>();
            m_CanvasGroup.blocksRaycasts = false;
            m_CanvasGroup.interactable = false;

            m_JoinUi = GetComponentInParent<PlayerJoinUI>();
            if (m_JoinUi != null)
            {
                m_JoinUi.PlayerChanged += Refresh;
                m_JoinUi.DeviceConnectionChanged += SetDisconnected;
            }

            Refresh();
        }

        private void OnDisable()
        {
            if (m_JoinUi != null)
            {
                m_JoinUi.PlayerChanged -= Refresh;
                m_JoinUi.DeviceConnectionChanged -= SetDisconnected;
                m_JoinUi = null;
            }

            if (m_CanvasGroup != null)
                m_CanvasGroup.alpha = 0f;
            m_IsDisconnected = false;
        }

        private void Update()
        {
#if UNITY_EDITOR
            if (m_InspectorPreviewActive)
                return;
#endif
            if (!m_IsDisconnected)
                return;

            m_CanvasGroup.alpha = FlashAlpha(Time.unscaledTime - m_DisconnectedAt);
        }

        private float FlashAlpha(float elapsed)
        {
            var phase = Mathf.FloorToInt(elapsed / Mathf.Max(0.05f, flashInterval));
            return (phase & 1) == 0 ? 1f : 0f;
        }

        private void Refresh()
        {
            SetDisconnected(m_JoinUi != null && m_JoinUi.IsDeviceDisconnected);
        }

        private void SetDisconnected(bool disconnected)
        {
            if (disconnected && !m_IsDisconnected)
                m_DisconnectedAt = Time.unscaledTime;

            m_IsDisconnected = disconnected;
#if UNITY_EDITOR
            if (m_InspectorPreviewActive)
                return;
#endif
            m_CanvasGroup.alpha = disconnected ? 1f : 0f;
        }

#if UNITY_EDITOR
        public void SetInspectorPreviewAlpha(float alpha)
        {
            m_CanvasGroup ??= GetComponent<CanvasGroup>();
            m_InspectorPreviewActive = true;
            m_CanvasGroup.alpha = alpha;
        }

        public void StopInspectorPreview(float previousAlpha)
        {
            m_InspectorPreviewActive = false;
            if (m_CanvasGroup == null)
                return;

            m_CanvasGroup.alpha = Application.isPlaying
                ? m_IsDisconnected ? FlashAlpha(Time.unscaledTime - m_DisconnectedAt) : 0f
                : previousAlpha;
        }
#endif
    }
}
