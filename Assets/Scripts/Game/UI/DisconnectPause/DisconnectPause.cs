using CQC.Game.Localization;
using CQC.Game.UI.Palette;
using CQC.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace CQC.Game.UI.DisconnectPause
{
    /// <summary>
    /// Pause on controller disconnect (Controls tab, on by default). When a pilot flying a ship loses their device
    /// mid-match the game pauses under a dim card. It resumes when every pilot has their device back, or when anyone
    /// presses a button to play on without them.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class DisconnectPause : MonoBehaviour
    {
        private const float k_Dim = 0.75f;

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static DisconnectPause s_Instance;

        private Canvas m_Canvas;
        private bool m_Paused;
        private float m_TimeScaleBefore = 1f;
        private float m_AcceptAfter;
        private System.IDisposable m_AnyButton;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (s_Instance != null)
                return;
            var root = new GameObject("Disconnect Pause");
            DontDestroyOnLoad(root);
            s_Instance = root.AddComponent<DisconnectPause>();
        }

        private void OnEnable() => InputUser.onChange += OnUserChange;

        private void OnDisable()
        {
            InputUser.onChange -= OnUserChange;
            Resume();
        }

        private void OnUserChange(InputUser user, InputUserChange change, InputDevice device)
        {
            if (change == InputUserChange.DeviceLost) {
                // Only users flying a ship have actions associated (see ShipInput.AssignUser).
                if (!m_Paused && user.actions != null && GameSettingsHub.Current.PauseOnDisconnect)
                    Pause();
            } else if (change == InputUserChange.DeviceRegained && m_Paused && !AnyPilotMissingDevice()) {
                Resume();
            }
        }

        private static bool AnyPilotMissingDevice()
        {
            foreach (var user in InputUser.all)
                if (user.actions != null && user.lostDevices.Count > 0)
                    return true;
            return false;
        }

        private void Pause()
        {
            m_Paused = true;
            m_TimeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            if (m_Canvas == null)
                Build();
            m_Canvas.gameObject.SetActive(true);
            // A short grace so a button already held when the pad dropped doesn't dismiss the card at once.
            m_AcceptAfter = Time.unscaledTime + 0.5f;
            m_AnyButton = InputSystem.onAnyButtonPress.Call(_ => {
                if (Time.unscaledTime >= m_AcceptAfter)
                    Resume();
            });
        }

        private void Resume()
        {
            m_AnyButton?.Dispose();
            m_AnyButton = null;
            if (!m_Paused)
                return;
            m_Paused = false;
            Time.timeScale = m_TimeScaleBefore;
            AudioListener.pause = false;
            if (m_Canvas != null)
                m_Canvas.gameObject.SetActive(false);
        }

        private void Build()
        {
            var root = new GameObject("Overlay", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            m_Canvas = root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = short.MaxValue - 1;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            var dim = Child("Dim", root.transform).gameObject.AddComponent<Image>();
            var dimColour = Superficial35Palette.Black;
            dimColour.a = k_Dim;
            dim.color = dimColour;
            Stretch(dim.rectTransform);

            var card = Child("Card", root.transform);
            card.sizeDelta = new Vector2(1100f, 220f);
            var plate = card.gameObject.AddComponent<Image>();
            plate.color = Superficial35Palette.Ink;

            var accent = Child("Accent", card).gameObject.AddComponent<Image>();
            accent.color = Superficial35Palette.Primary;
            accent.rectTransform.anchorMin = new Vector2(0f, 0f);
            accent.rectTransform.anchorMax = new Vector2(0f, 1f);
            accent.rectTransform.pivot = new Vector2(0f, 0.5f);
            accent.rectTransform.sizeDelta = new Vector2(12f, 0f);

            Text(card, "Title", TextTables.Ui("Pause.Disconnected"), 64f, Superficial35Palette.White, 36f);
            Text(card, "Hint", TextTables.Ui("Pause.DisconnectedHint"), 32f, Superficial35Palette.TextMuted, -56f);
            root.SetActive(false);
        }

        private static RectTransform Child(string name, Transform parent)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return (RectTransform)go.transform;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }

        private static void Text(RectTransform parent, string name, string value, float size, Color colour, float y)
        {
            var rect = Child(name, parent);
            rect.anchorMin = new Vector2(0f, 0.5f);
            rect.anchorMax = new Vector2(1f, 0.5f);
            rect.sizeDelta = new Vector2(-80f, size + 16f);
            rect.anchoredPosition = new Vector2(0f, y);
            var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
            text.text = value;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAlignmentOptions.Center;
            text.raycastTarget = false;
        }
    }
}
