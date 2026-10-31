using UnityEngine;
using UnityEngine.UI;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Loading
{
    /// <summary>
    /// Displays the loading state published by <see cref="GameStartupCoordinator"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(CanvasGroup))]
    [ExecuteAlways]
    public sealed class LoadingScreen : MonoBehaviour
    {
        [Header("Coordinator")]
        [SerializeField] private GameStartupCoordinator coordinator;

        [Header("Output")]
        [SerializeField] private PixelatedLoadingBarImage progressBar;
        [SerializeField] private Text percentageText;
        [SerializeField] private Text loadingInfoText;

        [Header("Copy")]
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString loadingPrefixText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString completeTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString failedPrefixText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString waitingTextText = new();

        [Header("Scene Fade")]
        [SerializeField, Min(0.01f)] private float fadeInDuration = 0.35f;
        [SerializeField, Min(0.01f)] private float fadeOutDuration = 0.35f;

        private const int k_SortingOrder = 1000;

        private CanvasGroup m_CanvasGroup;
        private float m_FadeTarget = 1f;

#if UNITY_EDITOR
        private bool m_EditorPreview;
        private float m_EditorPreviewProgress;
        private string m_EditorPreviewStatus = "Preparing game";
        private bool m_EditorPreviewFailed;
        private bool m_EditorPreviewLoading = true;
#endif

        private void Awake()
        {
            EnsureReferences();

            // Scenes loaded during loading (split screen divider, HUDs) use canvases at order 0 and would
            // otherwise draw over this screen.
            var canvas = GetComponentInParent<Canvas>(true);
            if (canvas != null && Application.isPlaying)
            {
                canvas = canvas.rootCanvas;
                canvas.overrideSorting = true;
                canvas.sortingOrder = k_SortingOrder;
            }

            m_CanvasGroup.alpha = 0f;
            m_FadeTarget = 1f;

            var progress = coordinator != null ? coordinator.LoadingProgress : 0f;
            var failed = coordinator != null && coordinator.HasLoadingFailed;
            var isComplete = coordinator != null
                && !coordinator.IsLoading
                && !failed
                && progress >= 1f;
            progressBar?.SetStateImmediate(progress, isComplete, failed);
        }

        private void OnValidate()
        {
            fadeInDuration = Mathf.Max(0.01f, fadeInDuration);
            fadeOutDuration = Mathf.Max(0.01f, fadeOutDuration);
            EnsureReferences();
        }

        private void Update()
        {
            if (!Application.isPlaying)
            {
#if UNITY_EDITOR
                if (m_EditorPreview)
                {
                    m_CanvasGroup.alpha = 1f;
                    ApplyState(m_EditorPreviewProgress, m_EditorPreviewStatus,
                        m_EditorPreviewFailed, m_EditorPreviewLoading);
                }
#endif
                return;
            }

            var fadeSpeed = m_FadeTarget > m_CanvasGroup.alpha
                ? 1f / fadeInDuration
                : 1f / fadeOutDuration;
            m_CanvasGroup.alpha = Mathf.MoveTowards(
                m_CanvasGroup.alpha,
                m_FadeTarget,
                fadeSpeed * Time.unscaledDeltaTime);

            if (coordinator == null)
            {
                if (loadingInfoText != null)
                    loadingInfoText.text = $"{loadingPrefixText.Resolve()} {waitingTextText.Resolve()}";
                return;
            }

            ApplyState(coordinator.LoadingProgress, coordinator.LoadingStatus,
                coordinator.HasLoadingFailed, coordinator.IsLoading);

            if (!coordinator.IsLoading && !coordinator.HasLoadingFailed && coordinator.LoadingProgress >= 1f)
                m_FadeTarget = 0f;
        }

        private void EnsureReferences()
        {
            if (m_CanvasGroup == null)
                m_CanvasGroup = GetComponent<CanvasGroup>();

            if (coordinator == null)
                coordinator = FindAnyObjectByType<GameStartupCoordinator>(FindObjectsInactive.Include);

            if (progressBar == null)
                progressBar = GetComponentInChildren<PixelatedLoadingBarImage>(true);
        }

#if UNITY_EDITOR
        public void SetEditorPreviewState(float progress, string status, bool failed, bool isLoading)
        {
            EnsureReferences();
            m_EditorPreview = true;
            m_EditorPreviewProgress = Mathf.Clamp01(progress);
            m_EditorPreviewStatus = status;
            m_EditorPreviewFailed = failed;
            m_EditorPreviewLoading = isLoading;
            m_CanvasGroup.alpha = 1f;
            ApplyState(m_EditorPreviewProgress, m_EditorPreviewStatus,
                m_EditorPreviewFailed, m_EditorPreviewLoading);
        }

        public void ClearEditorPreview()
        {
            m_EditorPreview = false;
            progressBar?.SetStateImmediate(0f, false, false);
        }
#endif

        private void ApplyState(float progress, string status, bool failed, bool isLoading)
        {
            var targetProgress = Mathf.Clamp01(progress);
            var isComplete = !failed && !isLoading && targetProgress >= 1f;
            progressBar?.SetState(targetProgress, isComplete, failed);

            var displayedProgress = progressBar != null
                ? progressBar.DisplayedProgress01
                : targetProgress;
            var percent = Mathf.RoundToInt(displayedProgress * 100f);

            if (percentageText != null)
                percentageText.text = $"{percent:000}%";

            if (loadingInfoText == null)
                return;

            var prefix = failed ? failedPrefixText.Resolve()
                : isComplete ? completeTextText.Resolve()
                : loadingPrefixText.Resolve();
            loadingInfoText.text = string.IsNullOrWhiteSpace(status)
                ? prefix
                : $"{prefix} {status.ToUpperForLocale()}";
        }
    }
}
