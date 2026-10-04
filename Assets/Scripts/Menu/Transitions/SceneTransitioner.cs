using System;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.ResourceManagement.AsyncOperations;
using UnityEngine.ResourceManagement.ResourceProviders;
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
        private const float CoverDuration = 0.12f;
        private const float RevealDuration = 0.16f;
        private const int SettleFrames = 2;
        // The player is waiting behind the curtain, so the load gets the most per-frame integration time and runs first.
        private const ThreadPriority TransitionLoadingPriority = ThreadPriority.High;
        private const int TransitionOperationPriority = 100;

        private static SceneTransitioner s_Instance;

        private SceneWipeGraphic m_Wipe;
        private SceneWipeGraphic m_Edge;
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

        /// <summary>
        /// Starts a transition. Addressable scenes load through Addressables, others through the build scene list.
        /// Returns false if one is already running or the scene is not loadable.
        /// </summary>
        public bool TryTransitionTo(SceneReference scene, Material curtainMaterial = null)
        {
            if (m_Busy)
                return false;

            // Kept between transitions; null leaves the previous (or default UI) material in place.
            if (curtainMaterial != null)
                m_Wipe.material = curtainMaterial;

            if (scene == null) {
                Debug.LogError("[SceneTransitioner] No scene reference supplied.", this);
                return false;
            }

            if (scene.TryGetAddress(out var address)) {
                _ = TransitionAsync(address, -1);
                return true;
            }

            if (!scene.TryGetBuildIndex(out var buildIndex) || buildIndex < 0) {
                Debug.LogError($"[SceneTransitioner] Scene '{scene.Name}' is neither addressable nor in the active Build Profile scene list.", this);
                return false;
            }

            _ = TransitionAsync(null, buildIndex);
            return true;
        }

        private async Awaitable TransitionAsync(string address, int buildIndex)
        {
            m_Busy = true;
            var token = destroyCancellationToken;
            EventSystem eventSystem = null;
            var previousLoadingPriority = Application.backgroundLoadingPriority;
            Application.backgroundLoadingPriority = TransitionLoadingPriority;
            try {
                // No navigation/submit into the outgoing menu once the choice is made; the wipe blocks pointer input.
                eventSystem = EventSystem.current;
                if (eventSystem != null)
                    eventSystem.enabled = false;

                // Load during the cover animation so short loads cost nothing extra.
                ISceneLoad loader = address != null ? new AddressableSceneLoad(address) : new BuiltInSceneLoad(buildIndex);
                if (!loader.IsValid) {
                    Debug.LogError("[SceneTransitioner] Could not begin loading the target scene.", this);
                    if (eventSystem != null)
                        eventSystem.enabled = true;
                    return;
                }

                m_Wipe.gameObject.SetActive(true);
                m_Edge.gameObject.SetActive(true);
                await AnimateAsync(true, CoverDuration);

                while (!loader.IsReady)
                    await Awaitable.NextFrameAsync(token);

                if (loader.Failed) {
                    Debug.LogError($"[SceneTransitioner] Scene load failed: {loader.Error}", this);
                    if (eventSystem != null)
                        eventSystem.enabled = true;
                    await AnimateAsync(false, RevealDuration);
                    return;
                }

                loader.Activate();
                while (!loader.IsActivated)
                    await Awaitable.NextFrameAsync(token);

                SceneSwapped?.Invoke(SceneManager.GetActiveScene());

                // Let Start, layout and first-frame async work (e.g. button population) land behind the curtain.
                for (int i = 0; i < SettleFrames; i++)
                    await Awaitable.NextFrameAsync(token);

                await AnimateAsync(false, RevealDuration);
            } catch (OperationCanceledException) {
            } finally {
                Application.backgroundLoadingPriority = previousLoadingPriority;
                if (m_Wipe != null) {
                    m_Wipe.gameObject.SetActive(false);
                    m_Edge.gameObject.SetActive(false);
                }
                m_Busy = false;
            }
        }

        private interface ISceneLoad
        {
            bool IsValid { get; }
            bool IsReady { get; }
            bool Failed { get; }
            string Error { get; }
            bool IsActivated { get; }
            void Activate();
        }

        private sealed class BuiltInSceneLoad : ISceneLoad
        {
            private readonly AsyncOperation m_Operation;

            public BuiltInSceneLoad(int buildIndex)
            {
                m_Operation = SceneManager.LoadSceneAsync(buildIndex, LoadSceneMode.Single);
                if (m_Operation != null) {
                    m_Operation.allowSceneActivation = false;
                    m_Operation.priority = TransitionOperationPriority;
                }
            }

            public bool IsValid => m_Operation != null;
            // Scene loads park at 0.9 until activation is allowed.
            public bool IsReady => m_Operation.progress >= 0.9f;
            public bool Failed => false;
            public string Error => null;
            public bool IsActivated => m_Operation.isDone;
            public void Activate() => m_Operation.allowSceneActivation = true;
        }

        private sealed class AddressableSceneLoad : ISceneLoad
        {
            private AsyncOperationHandle<SceneInstance> m_Handle;
            private AsyncOperation m_Activation;

            public AddressableSceneLoad(string address)
            {
                m_Handle = Addressables.LoadSceneAsync(address, LoadSceneMode.Single, activateOnLoad: false, TransitionOperationPriority);
            }

            public bool IsValid => m_Handle.IsValid();
            public bool IsReady => m_Handle.IsDone;
            public bool Failed => m_Handle.Status != AsyncOperationStatus.Succeeded;
            public string Error => m_Handle.OperationException?.Message;
            public bool IsActivated => m_Activation != null && m_Activation.isDone;
            public void Activate() => m_Activation = m_Handle.Result.ActivateAsync();
        }

        private async Awaitable AnimateAsync(bool covering, float duration)
        {
            var token = destroyCancellationToken;
            for (float elapsed = 0f; elapsed < duration; elapsed += Time.unscaledDeltaTime) {
                SetWipe(covering, elapsed / duration);
                await Awaitable.NextFrameAsync(token);
            }
            SetWipe(covering, 1f);
        }

        private void SetWipe(bool covering, float progress)
        {
            m_Wipe.SetState(covering, progress);
            m_Edge.SetState(covering, progress);
        }

        private static SceneTransitioner Create()
        {
            var root = new GameObject("Scene Transitioner", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            DontDestroyOnLoad(root);

            var canvas = root.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 32000;

            var curtain = CreateLayer(root.transform, "Stepped Wipe", SceneWipeGraphic.Layer.Curtain);
            var edge = CreateLayer(root.transform, "Stepped Wipe Edge", SceneWipeGraphic.Layer.Edge);

            var transitioner = root.AddComponent<SceneTransitioner>();
            transitioner.m_Wipe = curtain;
            transitioner.m_Edge = edge;
            // Swallows clicks on the outgoing and incoming menus while visible.
            curtain.raycastTarget = true;
            edge.raycastTarget = false;
            curtain.gameObject.SetActive(false);
            edge.gameObject.SetActive(false);
            return transitioner;
        }

        private static SceneWipeGraphic CreateLayer(Transform parent, string name, SceneWipeGraphic.Layer layer)
        {
            var layerObject = new GameObject(name, typeof(RectTransform), typeof(CanvasRenderer), typeof(SceneWipeGraphic));
            layerObject.transform.SetParent(parent, false);
            var rect = (RectTransform)layerObject.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = Vector2.zero;
            rect.offsetMax = Vector2.zero;
            var graphic = layerObject.GetComponent<SceneWipeGraphic>();
            graphic.DrawLayer = layer;
            return graphic;
        }
    }
}
