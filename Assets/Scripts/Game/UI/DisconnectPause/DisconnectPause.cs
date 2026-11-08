using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.Ship;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using CQC.Settings;
using DG.Tweening;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;
using UnityEngine.UI;

namespace CQC.Game.UI.DisconnectPause
{
    /// <summary>
    /// Pause on controller disconnect (Controls tab, on by default). When a pilot flying a ship loses their device
    /// mid-match the game pauses under a Cyan-tinted dim with a title plate, a row per pilot showing their controller
    /// state live, and a hint. It only resumes when someone presses Start / Enter; reconnecting alone never resumes.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class DisconnectPause : MonoBehaviour
    {
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static DisconnectPause s_Instance;

        /// <summary>True while the disconnect screen has the game paused.</summary>
        public static bool IsPaused => s_Instance != null && s_Instance.m_Paused;

        /// <summary>
        /// Set while another screen (the pause menu) has the game paused. A disconnect then waits, and the screen
        /// shows once this clears if a pilot's device is still lost.
        /// </summary>
        public static bool Blocked { get => s_Blocked; set => s_Blocked = value; }

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static bool s_Blocked;

        /// <summary>
        /// The frame the screen was dismissed on. The Start press that dismissed it is still "pressed this frame", so
        /// the pause menu checks this to avoid opening on the same press.
        /// </summary>
        public static int ResumedFrame => s_ResumedFrame;

        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static int s_ResumedFrame = -1;

        private sealed class Row
        {
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Strip;
            public TextMeshProUGUI Callsign;
            public TextMeshProUGUI Status;
        }

        private DisconnectPauseJuice m_Juice;
        private Canvas m_Canvas;
        private CanvasGroup m_Dim;
        private CanvasGroup m_Title;
        private CanvasGroup m_Hint;
        private CanvasGroup m_RowsGroup;
        private RectTransform m_TitleRect;
        private RectTransform m_HintRect;
        private RectTransform m_RowsRoot;
        private readonly List<Row> m_Rows = new();
        private int m_RowCount;
        private string m_ConnectedText;
        private string m_LostText;
        private TextMeshProUGUI m_HintText;
        private readonly List<string> m_GlyphPaths = new(1);
        private const string k_EnterPath = "<Keyboard>/enter";
        private const string k_StartPath = "<Gamepad>/start";
        private bool m_Paused;
        private float m_TimeScaleBefore = 1f;
        private float m_AcceptAfter;
        private bool m_PendingPause;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (s_Instance != null)
                return;
            var root = new GameObject("Disconnect Pause");
            DontDestroyOnLoad(root);
            s_Instance = root.AddComponent<DisconnectPause>();
        }

        private void Awake()
        {
            m_Juice = Addressables.LoadAssetAsync<DisconnectPauseJuice>(DisconnectPauseJuice.Address).WaitForCompletion();
            if (m_Juice == null)
                m_Juice = ScriptableObject.CreateInstance<DisconnectPauseJuice>();
        }

        private void OnEnable()
        {
            InputUser.onChange += OnUserChange;
            LastUsedInputDevice.Changed += RefreshHint;
            ControlGlyphs.ControlsChanged += RefreshHint;
        }

        private void OnDisable()
        {
            InputUser.onChange -= OnUserChange;
            LastUsedInputDevice.Changed -= RefreshHint;
            ControlGlyphs.ControlsChanged -= RefreshHint;
            Resume();
        }

        private void OnDestroy() => DOTween.Kill(this);

        private void OnUserChange(InputUser user, InputUserChange change, InputDevice device)
        {
            if (change == InputUserChange.DeviceLost && !m_Paused) {
                // Gameplay only: the pilot must be flying a live ship. Menus (join screen etc.) also associate
                // actions with users, so user.actions alone isn't enough.
                if (ShipInput.IsPiloting(user) && GameSettingsHub.Current.PauseOnDisconnect) {
                    if (Blocked)
                        m_PendingPause = true;
                    else
                        Pause();
                }
            } else if (m_Paused && (change == InputUserChange.DeviceLost || change == InputUserChange.DeviceRegained
                                    || change == InputUserChange.DevicePaired || change == InputUserChange.DeviceUnpaired)) {
                RefreshRows();
            }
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
            RefreshRows();
            RefreshHint();
            PlayIn();
            // A short grace so a button already held when the pad dropped doesn't dismiss the screen at once.
            m_AcceptAfter = Time.unscaledTime + m_Juice.acceptGrace;
        }

        private void Update()
        {
            if (m_PendingPause && !Blocked) {
                m_PendingPause = false;
                if (AnyPilotLost())
                    Pause();
            }
            if (m_Paused && Time.unscaledTime >= m_AcceptAfter && PressedContinue())
                Resume();
        }

        private static bool AnyPilotLost()
        {
            var users = InputUser.all;
            for (int i = 0; i < users.Count; i++)
                if (ShipInput.IsPiloting(users[i]) && users[i].lostDevices.Count > 0)
                    return true;
            return false;
        }

        /// <summary>
        /// Continue is Start on any gamepad or Enter on any keyboard: deliberate buttons not used in flight.
        /// </summary>
        private static bool PressedContinue()
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
                if (pads[i].startButton.wasPressedThisFrame)
                    return true;
            var keys = Keyboard.current;
            return keys != null && (keys.enterKey.wasPressedThisFrame || keys.numpadEnterKey.wasPressedThisFrame);
        }

        private void Resume()
        {
            if (!m_Paused)
                return;
            m_Paused = false;
            s_ResumedFrame = Time.frameCount;
            Time.timeScale = m_TimeScaleBefore;
            AudioListener.pause = false;
            if (m_Canvas != null)
                PlayOut();
        }

        private Sequence NewSequence() => DOTween.Sequence().SetUpdate(true).SetId(this).SetLink(gameObject);

        private void PlayIn()
        {
            var j = m_Juice;
            DOTween.Kill(this);
            m_Dim.alpha = m_Title.alpha = m_Hint.alpha = 0f;
            m_RowsGroup.alpha = 1f;
            var titlePos = new Vector2(0f, j.titleY);
            var hintPos = new Vector2(0f, j.hintY);
            m_TitleRect.anchoredPosition = titlePos + Vector2.down * j.slideIn;
            m_HintRect.anchoredPosition = hintPos + Vector2.down * j.slideIn;
            m_TitleRect.localScale = Vector3.one * j.titleSettleFrom;

            var seq = NewSequence();
            seq.Insert(0f, m_Dim.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(j.stagger, m_Title.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(j.stagger, m_TitleRect.DOAnchorPos(titlePos, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(j.stagger, m_TitleRect.DOScale(1f, j.partIn).SetEase(Ease.OutBack));
            for (int i = 0; i < m_RowCount; i++) {
                var row = m_Rows[i];
                float at = j.stagger * (2f + i);
                var target = row.Rect.anchoredPosition;
                row.Group.alpha = 0f;
                row.Rect.anchoredPosition = target + Vector2.down * j.slideIn;
                seq.Insert(at, row.Group.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, row.Rect.DOAnchorPos(target, j.partIn).SetEase(Ease.OutCubic));
            }
            float hintAt = j.stagger * (2f + m_RowCount);
            seq.Insert(hintAt, m_Hint.DOFade(1f, j.partIn).SetEase(Ease.OutCubic));
            seq.Insert(hintAt, m_HintRect.DOAnchorPos(hintPos, j.partIn).SetEase(Ease.OutCubic));
        }

        private void PlayOut()
        {
            var j = m_Juice;
            DOTween.Kill(this);
            var down = Vector2.down * j.slideIn;
            var seq = NewSequence();
            seq.Insert(0f, m_Hint.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_HintRect.DOAnchorPos(new Vector2(0f, j.hintY) + down, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_RowsGroup.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(j.stagger, m_Title.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(j.stagger, m_TitleRect.DOAnchorPos(new Vector2(0f, j.titleY) + down, j.partOut).SetEase(Ease.InCubic));
            seq.Insert(j.stagger * 2f, m_Dim.DOFade(0f, j.partOut).SetEase(Ease.InCubic));
            seq.OnComplete(() => m_Canvas.gameObject.SetActive(false));
        }

        /// <summary>One row per human pilot: player-colour edge strip, callsign, and live controller state.</summary>
        private void RefreshRows()
        {
            var j = m_Juice;
            var players = IPlayerDatabase.Get()?.Players;
            int count = 0;
            if (players != null) {
                foreach (var player in players) {
                    if (player == null || !player.InputUser.valid)
                        continue;
                    var row = count < m_Rows.Count ? m_Rows[count] : BuildRow();
                    bool lost = player.InputUser.lostDevices.Count > 0 || player.InputUser.pairedDevices.Count == 0;
                    row.Strip.color = player.PlayerColor;
                    row.Callsign.color = player.PlayerColor;
                    row.Callsign.text = player.PilotName;
                    row.Status.text = lost ? m_LostText : m_ConnectedText;
                    row.Status.color = lost ? Superficial35Palette.Red : Superficial35Palette.Green;
                    count++;
                }
            }
            m_RowCount = count;
            float step = j.rowSize.y + j.rowGap;
            float top = j.rowsY + (count - 1) * step * 0.5f;
            for (int i = 0; i < m_Rows.Count; i++) {
                m_Rows[i].Rect.gameObject.SetActive(i < count);
                m_Rows[i].Rect.anchoredPosition = new Vector2(0f, top - i * step);
            }
        }

        private void Build()
        {
            var j = m_Juice;
            var root = new GameObject("Overlay", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            m_Canvas = root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = short.MaxValue - 1;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;

            // Context-tinted dim, never neutral grey.
            var dim = Image("Dim", root.transform, j.dimTint, j.dimAlpha, null);
            Stretch(dim.rectTransform);
            m_Dim = dim.gameObject.AddComponent<CanvasGroup>();

            // Title: Cyan plate hugging dark caps text (MapSelect map-name style), with a black shadow plate below.
            var title = TextMesh("Title", root.transform, j.headingFont, j.titleSize, Superficial35Palette.Ink,
                TextTables.Ui("Pause.Disconnected").ToUpperInvariant());
            title.ForceMeshUpdate();
            var plateSize = title.GetPreferredValues() + j.titlePadding * 2f;
            m_TitleRect = NewRect("Title Plate", root.transform, plateSize);
            m_Title = m_TitleRect.gameObject.AddComponent<CanvasGroup>();
            var shadow = Image("Shadow", m_TitleRect, Superficial35Palette.Black, 0.6f, j.plateSprite);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            Stretch(Image("Plate", m_TitleRect, Superficial35Palette.Primary, 1f, j.plateSprite).rectTransform);
            title.rectTransform.SetParent(m_TitleRect, false);
            Stretch(title.rectTransform);

            m_RowsRoot = NewRect("Pilots", root.transform, Vector2.zero);
            m_RowsGroup = m_RowsRoot.gameObject.AddComponent<CanvasGroup>();
            m_ConnectedText = TextTables.Ui("Pause.ControllerConnected").ToUpperInvariant();
            m_LostText = TextTables.Ui("Pause.ControllerLost").ToUpperInvariant();

            // Hint: plain Ice line on the dim, no box.
            var hint = TextMesh("Hint", root.transform, j.bodyFont, j.hintSize, Superficial35Palette.Text, string.Empty);
            m_HintText = hint;
            m_HintRect = hint.rectTransform;
            m_HintRect.sizeDelta = new Vector2(1600f, j.hintSize * 1.3f);
            m_Hint = hint.gameObject.AddComponent<CanvasGroup>();

            root.SetActive(false);
        }

        /// <summary>
        /// Puts the Continue glyph into the hint for the last-used device: Enter for keyboard, Start for a gamepad
        /// (in that pad's own glyph style). Any device can still answer.
        /// </summary>
        private void RefreshHint()
        {
            if (m_HintText == null || !m_Paused)
                return;
            var set = LastUsedInputDevice.Current;
            if (set == InputGlyphSet.None)
                set = InputGlyphSet.KeyboardMouse;
            m_GlyphPaths.Clear();
            m_GlyphPaths.Add(set == InputGlyphSet.KeyboardMouse ? k_EnterPath : k_StartPath);

            var catalog = m_Juice.glyphCatalog;
            string glyph = null;
            if (catalog != null && catalog.TryGetTextGlyph(set, m_GlyphPaths[0], out _, out var spriteAsset)
                && InputGlyphTextFormatter.TryBuildList(catalog, set, m_GlyphPaths, out glyph))
                m_HintText.spriteAsset = spriteAsset;
            m_HintText.text = TextTables.Ui("Pause.DisconnectedHint")
                .Replace("[input]", glyph ?? string.Empty, System.StringComparison.Ordinal);
        }

        private Row BuildRow()
        {
            var j = m_Juice;
            var rect = NewRect("Pilot", m_RowsRoot, j.rowSize);
            var shadow = Image("Shadow", rect, Superficial35Palette.Black, 0.6f, j.plateSprite);
            Stretch(shadow.rectTransform);
            shadow.rectTransform.anchoredPosition = new Vector2(0f, -8f);
            Stretch(Image("Plate", rect, Superficial35Palette.BackgroundElevated, j.rowPlateAlpha, j.plateSprite).rectTransform);

            // Thin player-colour edge strip; colour stays an accent, not a fill.
            var strip = Image("Strip", rect, Superficial35Palette.White, 1f, null);
            strip.rectTransform.anchorMin = Vector2.zero;
            strip.rectTransform.anchorMax = new Vector2(0f, 1f);
            strip.rectTransform.pivot = new Vector2(0f, 0.5f);
            strip.rectTransform.sizeDelta = new Vector2(8f, -8f);
            strip.rectTransform.anchoredPosition = new Vector2(4f, 0f);

            var callsign = TextMesh("Callsign", rect, j.headingFont, j.rowTextSize, Superficial35Palette.White, string.Empty);
            callsign.alignment = TextAlignmentOptions.MidlineLeft;
            Stretch(callsign.rectTransform);
            callsign.rectTransform.offsetMin = new Vector2(36f, 0f);

            var status = TextMesh("Status", rect, j.bodyFont, j.rowTextSize * 0.8f, Superficial35Palette.Green, string.Empty);
            status.alignment = TextAlignmentOptions.MidlineRight;
            Stretch(status.rectTransform);
            status.rectTransform.offsetMax = new Vector2(-28f, 0f);

            var row = new Row {
                Rect = rect, Group = rect.gameObject.AddComponent<CanvasGroup>(), Strip = strip,
                Callsign = callsign, Status = status,
            };
            m_Rows.Add(row);
            return row;
        }

        private static RectTransform NewRect(string name, Transform parent, Vector2 size)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.sizeDelta = size;
            return rect;
        }

        private static Image Image(string name, Transform parent, Color colour, float alpha, Sprite sprite)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            colour.a = alpha;
            image.color = colour;
            image.sprite = sprite;
            image.type = sprite != null ? UnityEngine.UI.Image.Type.Sliced : UnityEngine.UI.Image.Type.Simple;
            image.pixelsPerUnitMultiplier = 1f;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
        }

        private static TextMeshProUGUI TextMesh(string name, Transform parent, TMP_FontAsset font, float size,
            Color colour, string value)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = colour;
            text.alignment = TextAlignmentOptions.CenterGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            text.text = value;
            return text;
        }
    }
}
