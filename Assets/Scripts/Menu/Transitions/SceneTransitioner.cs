using System;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace CQC.Game.Menu.Transitions
{
    /// <summary>
    /// Persistent menu scene changer: starts loading the target scene, covers the screen with a stepped wipe
    /// while it loads, swaps scenes under the curtain, then reveals the new scene. Created on first use.
    /// </summary>
    public sealed class SceneTransitioner : MonoBehaviour
    {
        private const float CoverDuration = 0.35f;
        private const float RevealDuration = 0.45f;
        private const int SettleFrames = 2;

        private static SceneTransitioner s_Instance;

        private SceneWipeGraphic m_Wipe;
        private bool m_Busy;

        public static bool IsTransitioning => s_Instance != null && s_Instance.m_Busy;

        public static SceneTransitioner Instance {
            get {
                if (s_Instance == null)
                    s_Instance = Create();
                return s_Instance;
            }
        }

        /// <summary>Raised once the curtain is closed and the new scene has been activated.</summary>
        public event Action<Scene> SceneSwapped;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => s_Instance = null;

        /// <summary>Starts a transition. Returns false if one is already running or the scene is not in the build.</summary>
        public bool TryTransitionTo(SceneReference scene)
        {
            if (m_Busy)
                return false;

            if (scene == null || !scene.TryGetBuildIndex(out var buildIndex) || buildIndex < 0) {
                Debug.LogError($"[SceneTransitioner] Scene '{scene?.Name}' is missing from the active Build Profile scene list.", this);
                return false;
            }

            _ = TransitionAsync(buildIndex);
            return true;
        }

        private async Awaitable TransitionAsync(int buildIndex)
        {
            m_Busy = true;
            var token = destroyCancellationToken;
            try {
                // No navigation/submit into the outgoing menu once the choice is made; the wipe blocks pointer input.
                var eventSystem = EventSystem.current;
                if (eventSystem != null)
                    eventSystem.enabled = false;

                // Load during the cover animation so short loads cost nothing extra.
                var load = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
                if (load == null) {
                    if (eventSystem != null)
                        eventSystem.enabled = true;
                    return;
                }
                load.allowSceneActivation = false;

                m_Wipe.gameObject.SetActive(true);
                await AnimateAsync(true, CoverDuration);

                // Scene loads park at 0.9 until activation is allowed.
                while (load.progress < 0.9f)
                    await Awaitable.NextFrameAsync(token);

                load.allowSceneActivation = true;
                while (!load.isDone)
                    await Awaitable.NextFrameAsync(token);

                SceneSwapped?.Invoke(SceneManager.GetActiveScene());

                // Let Start, layout and first-frame async work (e.g. button population) land behind the curtain.
                for (int i = 0; i < SettleFrames; i++)
                    await Awaitable.NextFrameAsync(token);

                await AnimateAsync(false, RevealDuration);
            } catch (OperationCanceledException) {
            } finally {
                if (m_Wipe != null)
                    m_Wipe.gameObject.SetActive(false);
                m_Busy = false;
            }
        }

        private async Awaitable AnimateAsync(bool covering, float duration)
        {
            var token = destroyCancellationToken;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime) {
                m_Wipe.SetState(covering, elapsed / duration);
                await Awaitable.NextFrameAsync(token);
            }
            m_Wipe.SetState(covering, 1f);
        }

        private static SceneTransitioner Create()
        {
            var root = new GameObject("Scene Transitioner", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            DontDestroyOnLoad(root);

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var wipeObject = new GameObject("Stepped Wipe", typeof(RectTransform), typeof(CanvasRenderer), typeof(SceneWipeGraphic));
            wipeObject.transform.SetParent(root.transform, false);
            var rect = (RectTransform)wipeObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;

            var transitioner = root.AddComponent<SceneTransitioner>();
            transitioner.m_Wipe = wipeObject.GetComponent<SceneWipeGraphic>();
            // Swallows clicks on the outgoing and incoming menus while visible.
            transitioner.m_Wipe.raycastTarget = true;
            wipeObject.SetActive(false);
            return transitioner;
        }
    }
}
