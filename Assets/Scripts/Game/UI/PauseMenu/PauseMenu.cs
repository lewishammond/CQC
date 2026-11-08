using System;
using System.Collections.Generic;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Menu.MainMenu;
using CQC.Game.Menu.Transitions;
using CQC.Game.Ship;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.InputSystem.Users;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using DisconnectPauseScreen = CQC.Game.UI.DisconnectPause.DisconnectPause;

namespace CQC.Game.UI.PauseMenu
{
    /// <summary>
    /// The in-match pause menu. Start (any pad) or Esc opens it while someone is flying. It freezes the match,
    /// shows a Cyan PAUSED plate over a Teal dim and a menu column in the main menu's look: Resume, Settings (the
    /// main menu's settings screen), Restart and Quit to Menu (both ask to confirm). Start, Cancel or Resume closes it.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class PauseMenu : MonoBehaviour
    {
        [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
        private static PauseMenu s_Instance;

        /// <summary>True while the pause menu is showing.</summary>
        public static bool IsOpen => s_Instance != null && s_Instance.m_Open;

        private enum Confirm { None, Restart, Quit }

        private PauseMenuJuice m_Juice;
        private MainMenuJuice m_Menu;

        private Canvas m_Canvas;
        private RectTransform m_CanvasRect;
        private CanvasGroup m_Dim;
        private RectTransform m_TitlePlate;
        private CanvasGroup m_TitleGroup;
        private RectTransform m_Column;
        private CanvasGroup m_ColumnGroup;
        private RectTransform m_ConfirmColumn;
        private CanvasGroup m_ConfirmGroup;
        private TMP_Text m_Question;
        private RectTransform m_Hints;
        private CanvasGroup m_HintsGroup;
        private BracketFrame m_FocusBrackets;
        private readonly List<MainMenuButton> m_Buttons = new();
        private readonly List<MainMenuButton> m_ConfirmButtons = new();
        private MainMenuButton m_LastFocused;
        private MainMenuButton m_ReturnFocus;
        private SettingsPanel m_Settings;
        private readonly Dictionary<RectTransform, Vector2> m_Rest = new();

        private GameObject m_OwnEventSystem;
        private InputAction m_CancelAction;

        private bool m_Open;
        private bool m_Leaving;
        private Confirm m_Confirm;
        private float m_TimeScaleBefore = 1f;
        private float m_ToggleAfter;

        private object TweenId => this;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            if (s_Instance != null)
                return;
            var root = new GameObject("Pause Menu");
            DontDestroyOnLoad(root);
            s_Instance = root.AddComponent<PauseMenu>();
        }

        private void Awake()
        {
            m_Juice = Addressables.LoadAssetAsync<PauseMenuJuice>(PauseMenuJuice.Address).WaitForCompletion();
            m_Menu = m_Juice != null ? m_Juice.menu : null;
            if (m_Menu == null) {
                Debug.LogError($"{nameof(PauseMenu)}: {nameof(PauseMenuJuice)} (address \"{PauseMenuJuice.Address}\") " +
                               "is missing or has no main menu juice; the pause menu is off.", this);
                enabled = false;
            }
        }

        private void OnEnable() => SceneManager.activeSceneChanged += OnActiveSceneChanged;

        private void OnDisable()
        {
            SceneManager.activeSceneChanged -= OnActiveSceneChanged;
            if (m_Open)
                CloseNow();
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
            m_Settings?.Dispose();
            if (s_Instance == this)
                s_Instance = null;
        }

        // ---------------------------------------------------------------- Open / close

        private void Update()
        {
            if (!m_Open) {
                if (Time.unscaledTime >= m_ToggleAfter && PressedPause(includeEscape: true) && CanOpen())
                    Open();
                return;
            }

            if (m_Leaving)
                return;
            if (m_Settings != null && m_Settings.IsOpen) {
                m_Settings.Tick();
                return;
            }
            // Escape closes through UI/Cancel; Start has no UI action, so it is read here.
            if (Time.unscaledTime >= m_ToggleAfter && PressedPause(includeEscape: false)) {
                if (m_Confirm != Confirm.None)
                    CloseConfirm();
                else
                    Resume();
                return;
            }

            // Focus never dies: a background click clears the selection, so put it back for pads and keyboards.
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject == null)
                Select(m_Confirm != Confirm.None ? m_ConfirmButtons[1] : m_LastFocused != null ? m_LastFocused : m_Buttons[0]);
        }

        private static bool PressedPause(bool includeEscape)
        {
            var pads = Gamepad.all;
            for (int i = 0; i < pads.Count; i++)
                if (pads[i].startButton.wasPressedThisFrame)
                    return true;
            var keys = Keyboard.current;
            return includeEscape && keys != null && keys.escapeKey.wasPressedThisFrame;
        }

        /// <summary>
        /// Only mid-match: after GO and before the match ends, someone is flying, nothing else has the game paused and
        /// no scene change is running.
        /// </summary>
        private static bool CanOpen()
        {
            if (!CQC.Game.Match.MatchRunner.HasInstance || !CQC.Game.Match.MatchRunner.Instance.IsRunning)
                return false;
            if (DisconnectPauseScreen.IsPaused || DisconnectPauseScreen.ResumedFrame == Time.frameCount || SceneTransitioner.IsTransitioning || Time.timeScale <= 0f)
                return false;
            var users = InputUser.all;
            for (int i = 0; i < users.Count; i++)
                if (ShipInput.IsPiloting(users[i]))
                    return true;
            return false;
        }

        private void Open()
        {
            m_Open = true;
            m_Leaving = false;
            m_Confirm = Confirm.None;
            DisconnectPauseScreen.Blocked = true;
            m_TimeScaleBefore = Time.timeScale;
            Time.timeScale = 0f;
            AudioListener.pause = true;
            m_ToggleAfter = Time.unscaledTime + m_Juice.toggleGrace;

            EnsureEventSystem();
            if (m_Canvas == null)
                Build();
            BindCancel(true);
            m_Canvas.gameObject.SetActive(true);
            m_ColumnGroup.interactable = true;
            m_ConfirmColumn.gameObject.SetActive(false);
            m_FocusBrackets.Root.gameObject.SetActive(true);
            PlayIn();
            m_LastFocused = m_Buttons[0];
            Select(m_Buttons[0]);
        }

        private void Resume()
        {
            if (!m_Open || m_Leaving)
                return;
            m_Open = false;
            BindCancel(false);
            Unfreeze();
            m_ToggleAfter = Time.unscaledTime + m_Juice.toggleGrace;
            PlayOut();
        }

        /// <summary>Restores time and audio and lets the disconnect screen run again.</summary>
        private void Unfreeze()
        {
            Time.timeScale = m_TimeScaleBefore;
            AudioListener.pause = false;
            DisconnectPauseScreen.Blocked = false;
        }

        /// <summary>Hides everything at once (scene change or disable).</summary>
        private void CloseNow()
        {
            m_Open = false;
            m_Leaving = false;
            BindCancel(false);
            Unfreeze();
            DOTween.Kill(TweenId);
            if (m_Settings != null && m_Settings.IsOpen)
                m_Settings.Back();
            if (m_Canvas != null)
                m_Canvas.gameObject.SetActive(false);
            ReleaseEventSystem();
        }

        // Restart / Quit stay frozen under the wipe and unfreeze once the next scene is active.
        private void OnActiveSceneChanged(Scene _, Scene __)
        {
            if (m_Open)
                CloseNow();
        }

        // ---------------------------------------------------------------- Actions

        private void OnResume(MainMenuButton _) => Resume();

        private void OnSettings(MainMenuButton button)
        {
            if (m_Leaving)
                return;
            m_ReturnFocus = button;
            m_Settings ??= CreateSettings();
            m_ColumnGroup.interactable = false;
            SetMenuVisible(false);
            m_Settings.Open();
        }

        private SettingsPanel CreateSettings()
        {
            var panel = new SettingsPanel(m_Menu, m_CanvasRect, m_Juice.hintTemplate);
            panel.Closed += OnSettingsClosed;
            return panel;
        }

        private void OnSettingsClosed()
        {
            SetMenuVisible(true);
            m_ColumnGroup.interactable = true;
            Select(m_ReturnFocus);
        }

        private void OnRestart(MainMenuButton button) => OpenConfirm(Confirm.Restart, button);
        private void OnQuit(MainMenuButton button) => OpenConfirm(Confirm.Quit, button);

        private void OpenConfirm(Confirm confirm, MainMenuButton from)
        {
            if (m_Leaving)
                return;
            m_Confirm = confirm;
            m_ReturnFocus = from;
            m_Question.text = TextTables.Ui(confirm == Confirm.Restart ? "Pause.ConfirmRestart" : "Pause.ConfirmQuit")
                .ToUpperForLocale();
            m_ConfirmButtons[0].GetComponentInChildren<TMP_Text>().text =
                TextTables.Ui(confirm == Confirm.Restart ? "Pause.Restart" : "Pause.QuitToMenu").ToUpperForLocale();

            m_ColumnGroup.interactable = false;
            Fade(m_ColumnGroup, false);
            m_ConfirmColumn.gameObject.SetActive(true);
            m_ConfirmGroup.interactable = true;
            DOTween.Kill(m_ConfirmGroup);
            Enter(DOTween.Sequence().SetId(m_ConfirmGroup).SetUpdate(true).SetLink(gameObject), 0f, m_ConfirmColumn,
                m_ConfirmGroup);
            // Safe default: Cancel has focus.
            Select(m_ConfirmButtons[1]);
        }

        private void CloseConfirm()
        {
            if (m_Confirm == Confirm.None)
                return;
            m_Confirm = Confirm.None;
            m_ConfirmGroup.interactable = false;
            DOTween.Kill(m_ConfirmGroup);
            m_ConfirmGroup.DOFade(0f, m_Menu.partOut).SetEase(Ease.InCubic).SetUpdate(true).SetId(m_ConfirmGroup)
                .OnComplete(() => m_ConfirmColumn.gameObject.SetActive(false));
            Fade(m_ColumnGroup, true);
            m_ColumnGroup.interactable = true;
            Select(m_ReturnFocus);
        }

        private void OnConfirmAccept(MainMenuButton _)
        {
            if (m_Leaving)
                return;
            var confirm = m_Confirm;
            if (confirm == Confirm.Restart && !GameStartupInfo.RestoreLastMatch()) {
                Debug.LogWarning($"{nameof(PauseMenu)}: no match to restart.", this);
                CloseConfirm();
                return;
            }
            var scene = confirm == Confirm.Restart ? m_Juice.loadingScene : m_Juice.mainMenuScene;
            if (!SceneTransitioner.Instance.TryTransitionTo(scene, m_Juice.curtainMaterial))
                return;
            if (confirm == Confirm.Quit) {
                GameStartupInfo.ClearPlaylist();
                GameStartupInfo.ClearMatchChoices();
            }
            m_Leaving = true;
            m_ConfirmGroup.interactable = false;
        }

        private void OnConfirmCancel(MainMenuButton _) => CloseConfirm();

        private void OnCancel(InputAction.CallbackContext _)
        {
            if (!m_Open || m_Leaving)
                return;
            if (m_Settings != null && m_Settings.IsOpen)
                m_Settings.Back();
            else if (m_Confirm != Confirm.None)
                CloseConfirm();
            else
                Resume();
        }

        // ---------------------------------------------------------------- Input plumbing

        /// <summary>Matches have no EventSystem; make one for the menu's lifetime if needed.</summary>
        private void EnsureEventSystem()
        {
            if (EventSystem.current != null)
                return;
            m_OwnEventSystem = new GameObject("Pause Menu Event System", typeof(EventSystem));
            m_OwnEventSystem.transform.SetParent(transform, false);
            var module = m_OwnEventSystem.AddComponent<InputSystemUIInputModule>();
            if (m_Juice.uiActions != null)
                module.actionsAsset = m_Juice.uiActions;
        }

        private void ReleaseEventSystem()
        {
            if (m_OwnEventSystem == null)
                return;
            Destroy(m_OwnEventSystem);
            m_OwnEventSystem = null;
        }

        private void BindCancel(bool bind)
        {
            if (m_CancelAction != null)
                m_CancelAction.performed -= OnCancel;
            m_CancelAction = null;
            if (!bind)
                return;
            var es = EventSystem.current;
            var module = es != null ? es.GetComponent<InputSystemUIInputModule>() : null;
            m_CancelAction = module != null && module.actionsAsset != null ? module.actionsAsset.FindAction("UI/Cancel") : null;
            if (m_CancelAction == null)
                return;
            m_CancelAction.performed += OnCancel;
            if (!m_CancelAction.enabled)
                m_CancelAction.Enable();
        }

        // ---------------------------------------------------------------- Motion

        private Sequence NewSequence() => DOTween.Sequence().SetId(TweenId).SetUpdate(true).SetLink(gameObject);

        private void PlayIn()
        {
            DOTween.Kill(TweenId);
            var seq = NewSequence();
            m_Dim.alpha = 0f;
            seq.Insert(0f, m_Dim.DOFade(1f, m_Menu.partIn).SetEase(Ease.OutCubic));
            Enter(seq, m_Menu.stagger, m_TitlePlate, m_TitleGroup);
            m_ColumnGroup.alpha = 1f;
            for (int i = 0; i < m_Buttons.Count; i++)
                Enter(seq, m_Menu.stagger * (2 + i), m_Buttons[i].Rect, m_Buttons[i].GetComponent<CanvasGroup>());
            Enter(seq, m_Menu.stagger * (2 + m_Buttons.Count), m_Hints, m_HintsGroup);
        }

        private void PlayOut()
        {
            DOTween.Kill(TweenId);
            var seq = NewSequence();
            seq.Insert(0f, m_HintsGroup.DOFade(0f, m_Menu.partOut).SetEase(Ease.InCubic));
            seq.Insert(0f, m_ColumnGroup.DOFade(0f, m_Menu.partOut).SetEase(Ease.InCubic));
            seq.Insert(m_Menu.stagger, m_TitleGroup.DOFade(0f, m_Menu.partOut).SetEase(Ease.InCubic));
            seq.Insert(m_Menu.stagger * 2f, m_Dim.DOFade(0f, m_Menu.partOut).SetEase(Ease.InCubic));
            seq.OnComplete(() => {
                m_Canvas.gameObject.SetActive(false);
                ReleaseEventSystem();
            });
        }

        /// <summary>Menu standard entrance: fade + slide up, OutCubic.</summary>
        private void Enter(Sequence seq, float at, RectTransform rect, CanvasGroup group)
        {
            // Rest positions are taken once, so a close mid-entrance can't leave parts lower each time.
            if (!m_Rest.TryGetValue(rect, out var rest))
                m_Rest[rect] = rest = rect.anchoredPosition;
            rect.anchoredPosition = rest - new Vector2(0f, m_Menu.SlideUp);
            group.alpha = 0f;
            seq.Insert(at, group.DOFade(1f, m_Menu.partIn).SetEase(Ease.OutCubic));
            seq.Insert(at, rect.DOAnchorPosY(rest.y, m_Menu.partIn).SetEase(Ease.OutCubic));
        }

        private void Fade(CanvasGroup group, bool visible)
        {
            DOTween.Kill(group);
            group.blocksRaycasts = visible;
            group.DOFade(visible ? 1f : 0f, visible ? m_Menu.partIn : m_Menu.partOut)
                .SetEase(visible ? Ease.OutCubic : Ease.InCubic).SetUpdate(true).SetId(group).SetLink(group.gameObject);
        }

        /// <summary>Fades the title, column and hints out (or back) so the settings screen owns the space.</summary>
        private void SetMenuVisible(bool visible)
        {
            Fade(m_TitleGroup, visible);
            Fade(m_ColumnGroup, visible);
            Fade(m_HintsGroup, visible);
            m_FocusBrackets.Root.gameObject.SetActive(visible);
        }

        // ---------------------------------------------------------------- Focus

        private void OnButtonFocused(MainMenuButton button)
        {
            if (m_Buttons.Contains(button))
                m_LastFocused = button;
            m_FocusBrackets.Root.SetParent(button.Rect.parent, false);
            // The rest position, not the current one: focus lands while the entrance is still sliding buttons up.
            m_FocusBrackets.Root.anchoredPosition = m_Rest.TryGetValue(button.Rect, out var rest) ? rest : button.Rect.anchoredPosition;
            m_FocusBrackets.Root.SetAsLastSibling();
            m_FocusBrackets.Lock(Superficial35Palette.Primary);
        }

        private static void Select(MainMenuButton button)
        {
            var es = EventSystem.current;
            if (es != null && button != null)
                es.SetSelectedGameObject(button.gameObject);
        }

        // ---------------------------------------------------------------- Building

        private void Build()
        {
            var j = m_Juice;
            var root = new GameObject("Overlay", typeof(RectTransform));
            root.transform.SetParent(transform, false);
            m_Canvas = root.AddComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            // Just under the disconnect screen.
            m_Canvas.sortingOrder = short.MaxValue - 2;
            var scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            m_CanvasRect = (RectTransform)root.transform;

            // Context-tinted dim, never neutral grey. It eats clicks so nothing under it reacts.
            var dimRect = MainMenuController.CreateRect("Dim", m_CanvasRect, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(dimRect);
            dimRect.offsetMin = dimRect.offsetMax = Vector2.zero;
            MainMenuController.AddPlate(dimRect, j.dimTint, j.dimAlpha, null).raycastTarget = true;
            m_Dim = dimRect.gameObject.AddComponent<CanvasGroup>();

            BuildTitle();
            m_Column = BuildColumn("Menu Column", out m_ColumnGroup);
            AddButton(m_Column, m_Buttons, "Pause.Resume", OnResume);
            AddButton(m_Column, m_Buttons, "Pause.Settings", OnSettings);
            AddButton(m_Column, m_Buttons, "Pause.Restart", OnRestart);
            AddButton(m_Column, m_Buttons, "Pause.QuitToMenu", OnQuit);
            SizeColumn(m_Column, m_Buttons.Count);

            m_ConfirmColumn = BuildColumn("Confirm Column", out m_ConfirmGroup);
            m_ConfirmColumn.anchoredPosition = new Vector2(0f, j.confirmTop);
            AddButton(m_ConfirmColumn, m_ConfirmButtons, "Pause.Restart", OnConfirmAccept);
            AddButton(m_ConfirmColumn, m_ConfirmButtons, "Pause.Cancel", OnConfirmCancel);
            SizeColumn(m_ConfirmColumn, m_ConfirmButtons.Count);
            m_Question = MainMenuController.CreateText("Question", m_ConfirmColumn, m_Menu.bodyFont, j.questionSize,
                Superficial35Palette.Text);
            MainMenuController.SetAnchors(m_Question.rectTransform, new Vector2(0.5f, 1f), new Vector2(0.5f, 0f));
            m_Question.rectTransform.sizeDelta = new Vector2(1600f, j.questionSize * 1.3f);
            m_Question.rectTransform.anchoredPosition = new Vector2(0f, j.questionGap);
            m_ConfirmColumn.gameObject.SetActive(false);

            m_FocusBrackets = new BracketFrame(m_Column, "Focus Brackets", m_Menu.buttonSize, m_Menu.focusBrackets, TweenId);
            MainMenuController.SetAnchors(m_FocusBrackets.Root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));

            BuildHints();
            root.SetActive(false);
        }

        private void BuildTitle()
        {
            var j = m_Juice;
            string title = TextTables.Ui("Pause.Title").ToUpperForLocale();
            m_TitlePlate = MainMenuController.CreateRect("Title Plate", m_CanvasRect, new Vector2(0.5f, 0.5f));
            m_TitleGroup = m_TitlePlate.gameObject.AddComponent<CanvasGroup>();
            m_TitleGroup.blocksRaycasts = false;

            var shadow = MainMenuController.CreateRect("Shadow", m_TitlePlate, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(shadow);
            shadow.offsetMin = new Vector2(0f, -8f);
            shadow.offsetMax = new Vector2(0f, -8f);
            MainMenuController.AddPlate(shadow, Superficial35Palette.Black, 0.6f, m_Menu.plateSprite);
            var plate = MainMenuController.CreateRect("Plate", m_TitlePlate, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(plate);
            plate.offsetMin = plate.offsetMax = Vector2.zero;
            MainMenuController.AddPlate(plate, Superficial35Palette.Primary, 1f, m_Menu.plateSprite);

            var text = MainMenuController.CreateText("Title", m_TitlePlate, m_Menu.headingFont, j.titleSize, Superficial35Palette.Ink);
            MainMenuController.Stretch(text.rectTransform);
            text.rectTransform.offsetMin = text.rectTransform.offsetMax = Vector2.zero;
            text.text = title;
            var size = text.GetPreferredValues(title, 4000f, 400f);
            m_TitlePlate.sizeDelta = new Vector2(size.x, j.titleSize) + j.titlePadding * 2f;
            m_TitlePlate.anchoredPosition = new Vector2(0f, j.titleY);
        }

        private RectTransform BuildColumn(string name, out CanvasGroup group)
        {
            var column = MainMenuController.CreateRect(name, m_CanvasRect, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f));
            column.anchoredPosition = new Vector2(0f, m_Juice.columnTop);
            group = column.gameObject.AddComponent<CanvasGroup>();
            return column;
        }

        private void SizeColumn(RectTransform column, int count)
        {
            float height = count * m_Menu.buttonSize.y + Mathf.Max(0, count - 1) * m_Menu.buttonSpacing;
            column.sizeDelta = new Vector2(m_Menu.buttonSize.x, height);
        }

        /// <summary>A menu-column button, built exactly like the main menu's.</summary>
        private void AddButton(RectTransform column, List<MainMenuButton> list, string labelKey, Action<MainMenuButton> onSubmit)
        {
            var j = m_Menu;
            int index = list.Count;
            var rect = MainMenuController.CreateRect(labelKey, column, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            rect.sizeDelta = j.buttonSize;
            rect.anchoredPosition = new Vector2(j.buttonSize.x * 0.5f,
                -(index * (j.buttonSize.y + j.buttonSpacing) + j.buttonSize.y * 0.5f));
            rect.gameObject.AddComponent<CanvasGroup>();

            var plate = MainMenuController.AddPlate(rect, j.idle.background, j.idlePlateAlpha, j.plateSprite);
            plate.raycastTarget = true;

            var label = MainMenuController.CreateText("Label", rect, j.headingFont, j.buttonFontSize, j.idle.foreground);
            MainMenuController.Stretch(label.rectTransform, j.buttonTextInset);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.text = TextTables.Ui(labelKey).ToUpperForLocale();

            var button = rect.gameObject.AddComponent<MainMenuButton>();
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical, wrapAround = true };
            button.Init(j, plate, label, null);
            button.Focused += OnButtonFocused;
            button.Submitted += onSubmit;
            list.Add(button);
        }

        /// <summary>Bottom-centre hint bar: "[A] Select   [B] Resume", each prompt clickable.</summary>
        private void BuildHints()
        {
            m_Hints = MainMenuController.CreateRect("Hints", m_CanvasRect, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f));
            m_Hints.anchoredPosition = new Vector2(0f, m_Juice.hintsY);
            m_HintsGroup = m_Hints.gameObject.AddComponent<CanvasGroup>();
            if (m_Juice.hintTemplate == null)
                return;
            float x = 0f;
            x = AddHint("Pause.HintSelect", x, null);
            x = AddHint("Pause.HintResume", x + m_Juice.hintSpacing, () => OnCancel(default));
            m_Hints.sizeDelta = new Vector2(x, 0f);
        }

        private float AddHint(string key, float x, Action onClick)
        {
            var clone = Instantiate(m_Juice.hintTemplate.gameObject, m_Hints, false);
            clone.name = key;
            var rect = (RectTransform)clone.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, 0f);
            var group = clone.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = onClick != null;
            group.blocksRaycasts = onClick != null;
            if (clone.TryGetComponent(out InputGlyphs.EventSystemGlyphText glyphs))
                glyphs.Template = TextTables.Ui(key);
            if (clone.TryGetComponent(out InputGlyphs.PromptClick prompt)) {
                prompt.Configure(InputGlyphs.PromptClick.Target.Event);
                prompt.OnClick.RemoveAllListeners();
                if (onClick != null)
                    prompt.OnClick.AddListener(() => onClick());
                else
                    prompt.enabled = false;
            }
            var text = clone.GetComponent<TMP_Text>();
            text.ForceMeshUpdate();
            float width = text.preferredWidth;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            return x + width;
        }
    }
}
