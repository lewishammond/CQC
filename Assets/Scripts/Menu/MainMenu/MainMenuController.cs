using System;
using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Menu.Transitions;
using CQC.Game.Playlists.PlatformToolkit;
using CQC.Game.Playlists.Save;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The title screen. Builds its UI in code from <see cref="MainMenuJuice"/>: the Cyan title plate, the menu column
    /// with lock-on focus brackets, the credits panel and (Demo builds only) the wishlist banner. Plays the entrance on
    /// the beat grid, then starts the flyby traffic behind it.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Main Menu Controller")]
    public sealed class MainMenuController : MonoBehaviour
    {
        [SerializeField] private MainMenuJuice juice;
        [SerializeField, Tooltip("Root of the Screen Space Overlay canvas the menu is built in.")]
        private RectTransform canvasRect;
        [SerializeField] private MenuFlybyDirector flybys;
        [SerializeField, Tooltip("Where Play goes (Game Mode Select).")] private SceneTransitionTrigger playTrigger;

        [Header("Playlists")]
        [SerializeField, Tooltip("Where a playlist picked on the Playlists screen goes (Playlist Menu).")]
        private SceneTransitionTrigger playlistTrigger;
        [SerializeField, Tooltip("Turns saved content IDs back into game modes and maps.")] private GameModeDatabase gameModeDatabase;
        [SerializeField, Tooltip("UI/Remove: deletes the focused saved playlist.")] private InputActionReference removeAction;

        [Header("Hints")]
        [SerializeField, Tooltip("\"[Submit] Select\" hint, shown on the menu.")] private CanvasGroup selectHint;
        [SerializeField, Tooltip("\"[Cancel] Back\" hint, shown while the credits are open.")] private CanvasGroup backHint;
        [SerializeField, Tooltip("Click on the Back hint closes the credits.")] private PromptClick backPrompt;
        [SerializeField, Tooltip("UI/Cancel: closes the credits.")] private InputActionReference cancelAction;

        private readonly List<MainMenuButton> m_Buttons = new();
        private RectTransform m_Column;
        private CanvasGroup m_ColumnGroup;
        private RectTransform m_TitlePlate;
        private CanvasGroup m_TitleGroup;
        private TMP_Text m_Title;
        private TextRoll m_TitleRoll;
        private RectTransform m_Tagline;
        private CanvasGroup m_TaglineGroup;
        private BracketFrame m_FocusBrackets;
        private MainMenuButton m_LastFocused;
        private MainMenuButton m_CreditsButton;
        private RectTransform m_Banner;
        private CanvasGroup m_BannerGroup;

        private RectTransform m_Credits;
        private CanvasGroup m_CreditsGroup;
        private RectTransform m_CreditsPanel;
        private RectTransform m_CreditsViewport;
        private RectTransform m_CreditsContent;
        private float m_CreditsTime;
        private bool m_CreditsOpen;
        private SettingsPanel m_Settings;
        private PlaylistBrowserPanel m_Playlists;
        private MainMenuButton m_PlaylistsButton;
        private MainMenuButton m_SettingsButton;
        private bool m_Ready;
        private bool m_Leaving;

        private object TweenId => this;

        private void Awake()
        {
            if (juice == null || canvasRect == null) {
                Debug.LogError($"{nameof(MainMenuController)} needs its juice and canvas set.", this);
                enabled = false;
                return;
            }
            BuildTitle();
            BuildColumn();
#if CQC_DEMO
            BuildBanner();
#endif
            BuildCredits();
            m_Settings = new SettingsPanel(juice, canvasRect, backHint);
            m_Settings.Closed += CloseSettings;
#if !CQC_DEMO
            if (gameModeDatabase != null) {
                m_Playlists = new PlaylistBrowserPanel(juice, canvasRect, backHint, new PlatformToolkitPlaylistStorage(),
                    new GameModeDatabaseResolver(gameModeDatabase), removeAction);
                m_Playlists.Closed += ClosePlaylists;
                m_Playlists.PlaylistChosen += OnPlaylistChosen;
            } else {
                Debug.LogWarning($"{nameof(MainMenuController)} has no Game Mode Database; Playlists is unavailable.", this);
            }
#endif
            if (backPrompt != null)
                backPrompt.OnClick.AddListener(() => OnCancel(default));
            if (selectHint != null)
                selectHint.alpha = 0f;
            if (backHint != null)
                backHint.alpha = 0f;
        }

        private void OnEnable()
        {
            if (cancelAction != null && cancelAction.action != null)
                cancelAction.action.performed += OnCancel;
        }

        private void OnDisable()
        {
            if (cancelAction != null && cancelAction.action != null)
                cancelAction.action.performed -= OnCancel;
        }

        private void OnDestroy()
        {
            DOTween.Kill(TweenId);
            m_Settings?.Dispose();
            m_Playlists?.Dispose();
        }

        private void Start() => PlayEntrance();

        private void Update()
        {
#if UNITY_EDITOR
            // Debug: replay the whole entrance.
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame && !m_Leaving)
                UnityEngine.SceneManagement.SceneManager.LoadScene(gameObject.scene.buildIndex);
#endif
            if (m_CreditsOpen) {
                ScrollCredits(Time.unscaledDeltaTime);
                return;
            }
            if (m_Settings != null && m_Settings.IsOpen) {
                m_Settings.Tick();
                return;
            }
            if (m_Playlists != null && m_Playlists.IsOpen) {
                m_Playlists.Tick();
                return;
            }

            // Focus never dies: a background click clears the selection, so put it back for pads and keyboards.
            var es = EventSystem.current;
            if (m_Ready && !m_Leaving && es != null && es.currentSelectedGameObject == null)
                Select(m_LastFocused != null ? m_LastFocused : FirstInteractable());
        }

        // ---------------------------------------------------------------- Entrance

        private void PlayEntrance()
        {
            var j = juice;
            float titleAt = MatchIntroTiming.OnGrid(j.titleDelayBeats * j.beat, j.beat);
            float rollTime = j.titleRollBeats * j.beat;
            float taglineAt = MatchIntroTiming.OnGrid(titleAt + rollTime, j.beat);
            float buttonsAt = MatchIntroTiming.OnGrid(titleAt + j.buttonsDelayBeats * j.beat, j.beat);
            float bannerAt = MatchIntroTiming.OnGrid(buttonsAt + j.bannerDelayBeats * j.beat, j.beat);

            var seq = DOTween.Sequence().SetId(TweenId).SetUpdate(true);

            // Title: the plate rises in, then the letters roll onto it.
            Enter(seq, titleAt, m_TitlePlate, m_TitleGroup);
            m_Title.text = m_TitleRoll.Evaluate(0f);
            seq.Insert(titleAt, DOVirtual.Float(0f, 1f, rollTime, t => m_Title.text = m_TitleRoll.Evaluate(t))
                .SetEase(Ease.Linear));
            Enter(seq, taglineAt, m_Tagline, m_TaglineGroup);

            // Buttons stagger in; focus lands on Play once the first one has settled.
            for (int i = 0; i < m_Buttons.Count; i++)
                Enter(seq, buttonsAt + i * j.stagger, m_Buttons[i].Rect, m_Buttons[i].GetComponent<CanvasGroup>());
            seq.InsertCallback(buttonsAt + j.partIn, () => {
                m_Ready = true;
                Select(FirstInteractable());
                SetHints(menu: true, back: false);
            });

            if (m_Banner != null)
                Enter(seq, bannerAt, m_Banner, m_BannerGroup);

            if (flybys != null)
                flybys.Begin(j.firstPassBeats * j.beat);
        }

        /// <summary>Menu standard entrance: fade + slide up, OutCubic.</summary>
        private void Enter(Sequence seq, float at, RectTransform rect, CanvasGroup group)
        {
            if (rect == null || group == null)
                return;
            var rest = rect.anchoredPosition;
            rect.anchoredPosition = rest - new Vector2(0f, juice.SlideUp);
            group.alpha = 0f;
            seq.Insert(at, group.DOFade(1f, juice.partIn).SetEase(Ease.OutCubic));
            seq.Insert(at, rect.DOAnchorPosY(rest.y, juice.partIn).SetEase(Ease.OutCubic));
        }

        // ---------------------------------------------------------------- Actions

        private void OnPlay(MainMenuButton _)
        {
            if (m_Leaving || playTrigger == null || !playTrigger.TryTrigger())
                return;
            m_Leaving = true;
            m_ColumnGroup.interactable = false;
            // Exit: reversed entrance, quicker.
            m_ColumnGroup.DOFade(0f, juice.partOut).SetEase(Ease.InCubic).SetId(TweenId).SetUpdate(true);
            SetHints(menu: false, back: false);
        }

#if CQC_DEMO
        private void OnWishlist(MainMenuButton _) => StorePages.Open(new StorePageInfo(juice.steamAppId, juice.storeUrl));
#endif

        private void OnQuit(MainMenuButton _)
        {
            if (m_Leaving)
                return;
            m_Leaving = true;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.isPlaying = false;
#else
            Application.Quit();
#endif
        }

        private void OnCancel(InputAction.CallbackContext _)
        {
            if (m_CreditsOpen)
                CloseCredits();
            else if (m_Settings != null && m_Settings.IsOpen)
                m_Settings.Back();
            else if (m_Playlists != null && m_Playlists.IsOpen)
                m_Playlists.Back();
        }

        private void OnButtonFocused(MainMenuButton button)
        {
            m_LastFocused = button;
            m_FocusBrackets.Root.anchoredPosition = button.Rect.anchoredPosition;
            m_FocusBrackets.Root.SetAsLastSibling();
            m_FocusBrackets.Lock(Superficial35Palette.Primary);
        }

        private void Select(MainMenuButton button)
        {
            var es = EventSystem.current;
            if (es != null && button != null)
                es.SetSelectedGameObject(button.gameObject);
        }

        private MainMenuButton FirstInteractable()
        {
            foreach (var button in m_Buttons) {
                if (button.IsInteractable())
                    return button;
            }
            return null;
        }

        private void SetHints(bool menu, bool back)
        {
            Fade(selectHint, menu);
            Fade(backHint, back);
        }

        private void Fade(CanvasGroup group, bool visible)
        {
            if (group == null)
                return;
            DOTween.Kill(group);
            group.interactable = visible;
            group.blocksRaycasts = visible;
            group.DOFade(visible ? 1f : 0f, visible ? juice.partIn : juice.partOut)
                .SetEase(visible ? Ease.OutCubic : Ease.InCubic).SetUpdate(true).SetLink(group.gameObject);
        }

        // ---------------------------------------------------------------- Settings

        private void OpenSettings(MainMenuButton button)
        {
            if (m_Leaving || m_CreditsOpen || m_Settings.IsOpen)
                return;
            m_SettingsButton = button;
            m_ColumnGroup.interactable = false;
            SetMenuVisible(false);
            m_Settings.Open();
            SetHints(menu: false, back: false);
        }

        private void CloseSettings()
        {
            SetMenuVisible(true);
            m_ColumnGroup.interactable = true;
            Select(m_SettingsButton);
            SetHints(menu: true, back: false);
        }

        /// <summary>Fades the title, tagline and column out (or back) so the settings screen owns the space.</summary>
        private void SetMenuVisible(bool visible)
        {
            foreach (var group in new[] { m_TitleGroup, m_TaglineGroup, m_ColumnGroup, m_BannerGroup }) {
                if (group == null)
                    continue;
                DOTween.Kill(group);
                group.DOFade(visible ? 1f : 0f, visible ? juice.partIn : juice.partOut)
                    .SetEase(visible ? Ease.OutCubic : Ease.InCubic).SetUpdate(true).SetLink(group.gameObject);
            }
            if (m_FocusBrackets != null)
                m_FocusBrackets.Root.gameObject.SetActive(visible);
        }

        // ---------------------------------------------------------------- Playlists

        private void OpenPlaylists(MainMenuButton button)
        {
            if (m_Leaving || m_CreditsOpen || m_Settings.IsOpen || m_Playlists == null || m_Playlists.IsOpen)
                return;
            m_PlaylistsButton = button;
            m_ColumnGroup.interactable = false;
            SetMenuVisible(false);
            m_Playlists.Open();
            SetHints(menu: false, back: false);
        }

        private void ClosePlaylists()
        {
            if (m_Leaving)
                return;
            SetMenuVisible(true);
            m_ColumnGroup.interactable = true;
            Select(m_PlaylistsButton);
            SetHints(menu: true, back: false);
        }

        private void OnPlaylistChosen()
        {
            if (m_Leaving || playlistTrigger == null || !playlistTrigger.TryTrigger()) {
                GameStartupInfo.ClearPlaylist();
                return;
            }
            m_Leaving = true;
        }

        // ---------------------------------------------------------------- Credits

        private void OpenCredits(MainMenuButton _)
        {
            if (m_CreditsOpen || m_Leaving)
                return;
            m_CreditsOpen = true;
            m_CreditsTime = 0f;
            m_CreditsContent.anchoredPosition = Vector2.zero;
            m_ColumnGroup.interactable = false;
            var es = EventSystem.current;
            if (es != null)
                es.SetSelectedGameObject(null);

            m_Credits.gameObject.SetActive(true);
            m_Credits.SetAsLastSibling();
            DOTween.Kill(m_CreditsGroup);
            m_CreditsGroup.alpha = 0f;
            m_CreditsGroup.DOFade(1f, juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Credits.gameObject);
            m_CreditsPanel.anchoredPosition = new Vector2(0f, -juice.SlideUp);
            m_CreditsPanel.DOAnchorPosY(0f, juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Credits.gameObject);
            SetHints(menu: false, back: true);
        }

        private void CloseCredits()
        {
            if (!m_CreditsOpen)
                return;
            m_CreditsOpen = false;
            DOTween.Kill(m_CreditsGroup);
            m_CreditsGroup.DOFade(0f, juice.partOut).SetEase(Ease.InCubic).SetUpdate(true).SetLink(m_Credits.gameObject)
                .OnComplete(() => m_Credits.gameObject.SetActive(false));
            m_ColumnGroup.interactable = true;
            Select(m_CreditsButton);
            SetHints(menu: true, back: false);
        }

        // Rest at the top, scroll to the end, rest, start again.
        private void ScrollCredits(float dt)
        {
            m_CreditsTime += dt;
            float travel = Mathf.Max(0f, m_CreditsContent.rect.height - m_CreditsViewport.rect.height);
            float speed = Mathf.Max(1f, juice.creditsScrollSpeed);
            float scrolling = travel / speed;
            if (m_CreditsTime > juice.creditsHold * 2f + scrolling)
                m_CreditsTime = 0f;
            float offset = Mathf.Clamp((m_CreditsTime - juice.creditsHold) * speed, 0f, travel);
            m_CreditsContent.anchoredPosition = new Vector2(0f, offset);
        }

        // ---------------------------------------------------------------- Building

        private void BuildTitle()
        {
            string title = TextTables.Ui("MainMenu.Title").ToUpperForLocale();
            m_TitleRoll = new TextRoll(title);

            m_TitlePlate = CreateRect("Title Plate", canvasRect, TopLeft);
            m_TitleGroup = m_TitlePlate.gameObject.AddComponent<CanvasGroup>();
            m_TitleGroup.blocksRaycasts = false;
            AddPlate(m_TitlePlate, Superficial35Palette.Primary, 1f, juice.plateSprite);

            m_Title = CreateText("Title", m_TitlePlate, juice.headingFont, juice.titleFontSize, Superficial35Palette.Black);
            Stretch(m_Title.rectTransform);
            // The plate hugs the settled title (MapSelect map-name style), so it doesn't resize while letters roll.
            var size = m_Title.GetPreferredValues(title, 4000f, 400f);
            m_TitlePlate.sizeDelta = new Vector2(size.x, juice.titleFontSize) + juice.titlePadding * 2f;
            m_TitlePlate.anchoredPosition = juice.titleOffset;

            var tagline = CreateText("Tagline", canvasRect, juice.bodyFont, juice.subtitleFontSize, Superficial35Palette.Text);
            tagline.text = TextTables.Ui("MainMenu.Tagline").ToUpperForLocale();
            tagline.alignment = TextAlignmentOptions.MidlineLeft;
            m_Tagline = tagline.rectTransform;
            SetAnchors(m_Tagline, TopLeft);
            m_Tagline.sizeDelta = new Vector2(Mathf.Max(m_TitlePlate.sizeDelta.x, tagline.preferredWidth), juice.subtitleFontSize + 8f);
            m_Tagline.anchoredPosition = juice.titleOffset + new Vector2(juice.titlePadding.x * 0.5f, -m_TitlePlate.sizeDelta.y - 14f);
            m_TaglineGroup = tagline.gameObject.AddComponent<CanvasGroup>();
            m_TaglineGroup.blocksRaycasts = false;
        }

        private void BuildColumn()
        {
            m_Column = CreateRect("Menu Column", canvasRect, TopLeft);
            m_ColumnGroup = m_Column.gameObject.AddComponent<CanvasGroup>();
            m_Column.anchoredPosition = juice.columnOffset;

            AddButton("MainMenu.Play", OnPlay);
#if CQC_DEMO
            AddButton("MainMenu.Wishlist", OnWishlist);
#endif
#if CQC_DEMO
            AddButton("MainMenu.Playlists", null, "MainMenu.ComingSoon"); // Not in the Demo.
#else
            AddButton("MainMenu.Playlists", OpenPlaylists);
#endif
            AddButton("MainMenu.Settings", OpenSettings);
            m_CreditsButton = AddButton("MainMenu.Credits", OpenCredits);
#if UNITY_STANDALONE || UNITY_EDITOR
            AddButton("MainMenu.Quit", OnQuit);
#endif
            float height = m_Buttons.Count * juice.buttonSize.y + Mathf.Max(0, m_Buttons.Count - 1) * juice.buttonSpacing;
            m_Column.sizeDelta = new Vector2(juice.buttonSize.x, height);

            m_FocusBrackets = new BracketFrame(m_Column, "Focus Brackets", juice.buttonSize, juice.focusBrackets, TweenId);
            SetAnchors(m_FocusBrackets.Root, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
        }

        /// <summary>Adds a column entry. A null <paramref name="onSubmit"/> makes it a not-yet-available entry with a tag.</summary>
        private MainMenuButton AddButton(string labelKey, Action<MainMenuButton> onSubmit, string tagKey = null)
        {
            int index = m_Buttons.Count;
            var rect = CreateRect(labelKey, m_Column, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            rect.sizeDelta = juice.buttonSize;
            rect.anchoredPosition = new Vector2(juice.buttonSize.x * 0.5f,
                -(index * (juice.buttonSize.y + juice.buttonSpacing) + juice.buttonSize.y * 0.5f));
            rect.gameObject.AddComponent<CanvasGroup>();

            var plate = AddPlate(rect, juice.idle.background, juice.idlePlateAlpha, juice.plateSprite);
            plate.raycastTarget = true;

            var label = CreateText("Label", rect, juice.headingFont, juice.buttonFontSize, juice.idle.foreground);
            Stretch(label.rectTransform, juice.buttonTextInset);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.text = TextTables.Ui(labelKey).ToUpperForLocale();

            TMP_Text tag = null;
            if (!string.IsNullOrEmpty(tagKey)) {
                tag = CreateText("Tag", rect, juice.bodyFont, juice.buttonTagFontSize, juice.disabled.foreground);
                Stretch(tag.rectTransform, juice.buttonTextInset);
                tag.alignment = TextAlignmentOptions.MidlineRight;
                tag.text = TextTables.Ui(tagKey).ToUpperForLocale();
            }

            var button = rect.gameObject.AddComponent<MainMenuButton>();
            button.navigation = new Navigation { mode = Navigation.Mode.Vertical, wrapAround = true };
            button.interactable = onSubmit != null;
            button.Init(juice, plate, label, tag);
            button.Focused += OnButtonFocused;
            if (onSubmit != null)
                button.Submitted += onSubmit;
            m_Buttons.Add(button);
            return button;
        }

#if CQC_DEMO
        private void BuildBanner()
        {
            m_Banner = CreateRect("Wishlist Banner", canvasRect, new Vector2(1f, 1f), new Vector2(1f, 1f));
            m_Banner.sizeDelta = juice.bannerSize;
            m_Banner.anchoredPosition = juice.bannerOffset;
            m_BannerGroup = m_Banner.gameObject.AddComponent<CanvasGroup>();

            var plate = AddPlate(m_Banner, Superficial35Palette.BackgroundElevated, 0.85f, juice.plateSprite);
            plate.raycastTarget = true;
            // Dark plate with a thin accent strip: colour stays an accent, not a block.
            var edge = CreateRect("Edge", m_Banner, Vector2.zero, new Vector2(0f, 0.5f));
            edge.anchorMax = new Vector2(0f, 1f);
            edge.sizeDelta = new Vector2(juice.bannerEdgeWidth, 0f);
            AddPlate(edge, Superficial35Palette.Primary, 1f, null);

            float inset = juice.bannerEdgeWidth + 28f;
            var heading = CreateText("Heading", m_Banner, juice.headingFont, 40f, Superficial35Palette.White);
            Stretch(heading.rectTransform, inset);
            heading.rectTransform.offsetMin = new Vector2(inset, juice.bannerSize.y * 0.5f - 6f);
            heading.alignment = TextAlignmentOptions.BottomLeft;
            heading.text = TextTables.Ui("MainMenu.WishlistBanner").ToUpperForLocale();

            var body = CreateText("Body", m_Banner, juice.bodyFont, 26f, Superficial35Palette.Text);
            Stretch(body.rectTransform, inset);
            body.rectTransform.offsetMax = new Vector2(-inset, -juice.bannerSize.y * 0.5f - 6f);
            body.alignment = TextAlignmentOptions.TopLeft;
            body.text = TextTables.Ui("MainMenu.WishlistBody");

            // Mouse route; pads use the Wishlist entry in the column.
            var click = m_Banner.gameObject.AddComponent<Button>();
            click.transition = Selectable.Transition.None;
            click.navigation = new Navigation { mode = Navigation.Mode.None };
            click.onClick.AddListener(() => {
                OnWishlist(null);
                Select(m_LastFocused); // The banner isn't navigable: hand focus back to the column.
            });
        }
#endif

        private void BuildCredits()
        {
            m_Credits = CreateRect("Credits", canvasRect, Vector2.zero, new Vector2(0.5f, 0.5f));
            Stretch(m_Credits);
            m_CreditsGroup = m_Credits.gameObject.AddComponent<CanvasGroup>();

            // Dim tinted to the context: the darkest swatch, never grey. A click on it closes the credits.
            var dim = AddPlate(m_Credits, Superficial35Palette.Black, juice.creditsDimAlpha, null);
            dim.raycastTarget = true;
            var dimClick = dim.gameObject.AddComponent<Button>();
            dimClick.transition = Selectable.Transition.None;
            dimClick.navigation = new Navigation { mode = Navigation.Mode.None };
            dimClick.onClick.AddListener(CloseCredits);

            m_CreditsPanel = CreateRect("Panel", m_Credits, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f));
            m_CreditsPanel.sizeDelta = juice.creditsPanelSize;
            var panelPlate = AddPlate(m_CreditsPanel, Superficial35Palette.BackgroundElevated, 0.92f, juice.plateSprite);
            panelPlate.raycastTarget = true; // Clicks on the panel don't reach the dim.
            var frame = CreateRect("Frame", m_CreditsPanel, Vector2.zero, new Vector2(0.5f, 0.5f));
            Stretch(frame);
            AddPlate(frame, Superficial35Palette.Primary, 1f, juice.frameSprite);

            // Heading in a Cyan title plate that hugs it.
            string headingText = TextTables.Ui("MainMenu.Credits").ToUpperForLocale();
            var headingPlate = CreateRect("Heading Plate", m_CreditsPanel, new Vector2(0.5f, 1f), new Vector2(0.5f, 0.5f));
            AddPlate(headingPlate, Superficial35Palette.Primary, 1f, juice.plateSprite);
            var heading = CreateText("Heading", headingPlate, juice.headingFont, 56f, Superficial35Palette.Black);
            Stretch(heading.rectTransform);
            heading.text = headingText;
            headingPlate.sizeDelta = new Vector2(heading.GetPreferredValues(headingText, 2000f, 200f).x, 56f) + new Vector2(32f, 12f) * 2f;
            headingPlate.anchoredPosition = Vector2.zero;

            m_CreditsViewport = CreateRect("Viewport", m_CreditsPanel, Vector2.zero, new Vector2(0.5f, 0.5f));
            Stretch(m_CreditsViewport, 48f);
            m_CreditsViewport.offsetMax = new Vector2(-48f, -(headingPlate.sizeDelta.y * 0.5f + 32f));
            m_CreditsViewport.gameObject.AddComponent<RectMask2D>();

            m_CreditsContent = CreateRect("Content", m_CreditsViewport, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f));
            m_CreditsContent.anchorMin = new Vector2(0f, 1f);
            m_CreditsContent.anchorMax = new Vector2(1f, 1f);
            m_CreditsContent.sizeDelta = Vector2.zero;
            var layout = m_CreditsContent.gameObject.AddComponent<VerticalLayoutGroup>();
            layout.childAlignment = TextAnchor.UpperCenter;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandHeight = false;
            layout.spacing = 10f;
            var fitter = m_CreditsContent.gameObject.AddComponent<ContentSizeFitter>();
            fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            if (juice.credits != null) {
                foreach (var section in juice.credits.Sections) {
                    if (section.heading != null && !section.heading.IsEmpty)
                        AddCreditsLine(section.heading.Resolve().ToUpperForLocale(), true);
                    foreach (var line in section.lines)
                        AddCreditsLine(line.Text, false);
                }
            }

            m_Credits.gameObject.SetActive(false);
        }

        private void AddCreditsLine(string text, bool isHeading)
        {
            if (string.IsNullOrEmpty(text))
                return;
            var line = CreateText(isHeading ? "Heading" : "Line", m_CreditsContent,
                isHeading ? juice.headingFont : juice.bodyFont,
                isHeading ? juice.creditsHeadingSize : juice.creditsLineSize,
                isHeading ? Superficial35Palette.White : Superficial35Palette.Text);
            line.alignment = TextAlignmentOptions.CenterGeoAligned;
            line.textWrappingMode = TextWrappingModes.Normal;
            line.text = text;
            if (isHeading)
                line.margin = new Vector4(0f, 24f, 0f, 0f);
        }

        // ---------------------------------------------------------------- Helpers

        [NoAutoStaticsCleanup] private static readonly Vector2 TopLeft = new(0f, 1f);

        internal static RectTransform CreateRect(string name, Transform parent, Vector2 anchor) => CreateRect(name, parent, anchor, anchor);

        internal static RectTransform CreateRect(string name, Transform parent, Vector2 anchor, Vector2 pivot)
        {
            var rect = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            SetAnchors(rect, anchor, pivot);
            return rect;
        }

        internal static void SetAnchors(RectTransform rect, Vector2 anchor) => SetAnchors(rect, anchor, anchor);

        internal static void SetAnchors(RectTransform rect, Vector2 anchor, Vector2 pivot)
        {
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = pivot;
        }

        internal static void Stretch(RectTransform rect, float inset = 0f)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = new Vector2(inset, 0f);
            rect.offsetMax = new Vector2(-inset, 0f);
        }

        /// <summary>A full-size Image on <paramref name="rect"/>: a 9-sliced pixel plate at native pixel size, or flat.</summary>
        internal static Image AddPlate(RectTransform rect, Color color, float alpha, Sprite sprite)
        {
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            if (sprite != null) {
                image.type = Image.Type.Sliced;
                image.pixelsPerUnitMultiplier = 1f;
            }
            color.a = alpha;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        internal static TMP_Text CreateText(string name, Transform parent, TMP_FontAsset font, float size, Color color)
        {
            var text = new GameObject(name, typeof(RectTransform), typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
            text.rectTransform.SetParent(parent, false);
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = TextAlignmentOptions.CenterGeoAligned;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }
    }
}
