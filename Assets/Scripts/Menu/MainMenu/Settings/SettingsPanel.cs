using System;
using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using CQC.Settings;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The settings screen, built in code from <see cref="SettingsSchema"/> in the main menu's own visual language: a
    /// Cyan title plate where the game title sits, a category strip (LB/RB or click), then one <see cref="SettingRow"/>
    /// per widget field in the menu column, all on the background with no framed box. Edits apply live through
    /// <see cref="GameSettingsHub"/>; Save (Y) writes GameSettings.xml, Reset (X) restores the category's defaults, and
    /// Back with unsaved edits asks Save / Discard.
    /// </summary>
    internal sealed class SettingsPanel
    {
        private readonly MainMenuJuice m_Juice;
        private readonly object m_TweenId = new();
        private readonly List<TMP_Text> m_Tabs = new();
        private readonly List<RectTransform> m_Pages = new();
        private readonly List<List<SettingRow>> m_Rows = new();
        private readonly List<(RectTransform rect, CanvasGroup group)> m_Parts = new();
        private readonly IReadOnlyList<SettingCategory> m_Categories;
        private readonly CanvasGroup m_HintTemplate;

        private RectTransform m_Root;
        private CanvasGroup m_Group;
        private RectTransform m_Underline;
        private TMP_Text m_Status;
        private RectTransform m_Hints;
        private RectTransform m_Confirm;
        private CanvasGroup m_ConfirmGroup;
        private MainMenuButton m_ConfirmSave;
        private MainMenuButton m_ConfirmDiscard;
        private int m_Page;
        private GameObject m_LastFocus;
        private InputAction m_SaveAction, m_ResetAction, m_NextAction, m_PreviousAction;

        /// <summary>Raised once the screen starts closing.</summary>
        public event Action Closed;

        public bool IsOpen { get; private set; }
        private bool ConfirmOpen => m_Confirm != null && m_Confirm.gameObject.activeSelf;

        /// <param name="hintTemplate">The menu's Back hint; cloned for this screen's prompts so they share its glyph setup.</param>
        public SettingsPanel(MainMenuJuice juice, RectTransform canvas, CanvasGroup hintTemplate)
        {
            m_Juice = juice;
            m_HintTemplate = hintTemplate;
            m_Categories = SettingsSchema.For<GameSettings>();
            Build(canvas);
        }

        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            _ = GameSettingsHub.LoadAsync();
            RefreshRows();
            m_Root.gameObject.SetActive(true);
            m_Root.SetAsLastSibling();
            HideConfirm(instant: true);
            m_Status.alpha = 0f;
            ShowPage(0, animate: false);
            BindInput(true);

            // Menu standard entrance, parts staggered.
            DOTween.Kill(m_TweenId);
            m_Group.alpha = 1f;
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            for (int i = 0; i < m_Parts.Count; i++) {
                var (rect, group) = m_Parts[i];
                var rest = rect.anchoredPosition;
                rect.anchoredPosition = rest - new Vector2(0f, m_Juice.slideUp);
                group.alpha = 0f;
                float at = i * m_Juice.stagger;
                seq.Insert(at, group.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, rect.DOAnchorPosY(rest.y, m_Juice.partIn).SetEase(Ease.OutCubic));
            }
            var rows = m_Rows.Count > 0 ? m_Rows[0] : null;
            Select(rows != null && rows.Count > 0 ? rows[0].gameObject : null);
        }

        /// <summary>Cancel / Back: closes the confirm, asks to save, or closes.</summary>
        public void Back()
        {
            if (!IsOpen)
                return;
            if (ConfirmOpen) {
                HideConfirm(instant: false);
                Select(m_LastFocus);
                return;
            }
            if (GameSettingsHub.IsDirty) {
                ShowConfirm();
                return;
            }
            Close();
        }

        /// <summary>Keeps a selection alive for pads (call every frame while open).</summary>
        public void Tick()
        {
            // Something in the menu stack can switch UI-map actions off after Open; keep ours live while open.
            if (IsOpen) {
                KeepEnabled(m_SaveAction);
                KeepEnabled(m_ResetAction);
                KeepEnabled(m_NextAction);
                KeepEnabled(m_PreviousAction);
            }
            var es = EventSystem.current;
            if (!IsOpen || es == null || es.currentSelectedGameObject != null)
                return;
            Select(ConfirmOpen ? m_ConfirmSave.gameObject : m_LastFocus != null ? m_LastFocus : FirstRow());
        }

        public void Dispose()
        {
            BindInput(false);
            DOTween.Kill(m_TweenId);
        }

        private void Close()
        {
            IsOpen = false;
            BindInput(false);
            DOTween.Kill(m_TweenId);
            m_Group.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic).SetId(m_TweenId).SetUpdate(true)
                .OnComplete(() => m_Root.gameObject.SetActive(false));
            Closed?.Invoke();
        }

        // ---------------------------------------------------------------- Input

        private void BindInput(bool bind)
        {
            if (bind && m_SaveAction == null) {
                var es = EventSystem.current;
                var asset = es != null && es.TryGetComponent(out InputSystemUIInputModule module) ? module.actionsAsset : null;
                if (asset != null) {
                    m_SaveAction = asset.FindAction("UI/Save");
                    m_ResetAction = asset.FindAction("UI/ResetRules");
                    m_NextAction = asset.FindAction("UI/NextTab");
                    m_PreviousAction = asset.FindAction("UI/PreviousTab");
                }
            }
            Hook(m_SaveAction, OnSaveInput, bind);
            Hook(m_ResetAction, OnResetInput, bind);
            Hook(m_NextAction, OnNextInput, bind);
            Hook(m_PreviousAction, OnPreviousInput, bind);
        }

        // The UI input module only enables the actions it uses itself, so enable these while the screen is open
        // (and put back the ones that were off before).
        private readonly HashSet<InputAction> m_EnabledByUs = new();

        private void KeepEnabled(InputAction action)
        {
            if (action == null || action.enabled)
                return;
            action.Enable();
            m_EnabledByUs.Add(action);
        }

        private void Hook(InputAction action, Action<InputAction.CallbackContext> handler, bool bind)
        {
            if (action == null)
                return;
            action.performed -= handler;
            if (bind) {
                action.performed += handler;
                if (!action.enabled) {
                    action.Enable();
                    m_EnabledByUs.Add(action);
                }
            } else if (m_EnabledByUs.Remove(action)) {
                action.Disable();
            }
        }

        private void OnSaveInput(InputAction.CallbackContext _) { if (!ConfirmOpen) Save(closeAfter: true); }
        private void OnResetInput(InputAction.CallbackContext _) { if (!ConfirmOpen) ResetCategory(); }
        private void OnNextInput(InputAction.CallbackContext _) { if (!ConfirmOpen) StepPage(1); }
        private void OnPreviousInput(InputAction.CallbackContext _) { if (!ConfirmOpen) StepPage(-1); }

        // ---------------------------------------------------------------- Actions

        private async void Save(bool closeAfter)
        {
            if (!IsOpen)
                return;
            await GameSettingsHub.SaveAsync();
            if (!IsOpen)
                return;
            if (closeAfter) {
                Close();
                return;
            }
            m_Status.text = TextTables.Ui("Settings.Saved").ToUpperForLocale();
            DOTween.Kill(m_Status);
            m_Status.alpha = 0f;
            DOTween.Sequence().SetId(m_Status).SetUpdate(true)
                .Append(m_Status.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic))
                .AppendInterval(m_Juice.settingsSavedHold)
                .Append(m_Status.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic))
                .SetLink(m_Status.gameObject);
        }

        private void ResetCategory()
        {
            if (!IsOpen || m_Page >= m_Categories.Count)
                return;
            var current = GameSettingsHub.Current;
            var defaults = GameSettingsHub.Defaults();
            foreach (var entry in m_Categories[m_Page].Entries)
                entry.SetValue(current, entry.GetValue(defaults));
            GameSettingsHub.Apply(current);
            RefreshRows();
        }

        private void OnConfirmSave(MainMenuButton _)
        {
            HideConfirm(instant: false);
            Save(closeAfter: true);
        }

        private void OnConfirmDiscard(MainMenuButton _)
        {
            HideConfirm(instant: false);
            GameSettingsHub.Revert();
            Close();
        }

        private void OnRowChanged(SettingRow _) => GameSettingsHub.Apply(GameSettingsHub.Current);

        private void RefreshRows()
        {
            foreach (var page in m_Rows)
                foreach (var row in page)
                    row.Refresh();
        }

        private void StepPage(int direction)
        {
            if (!IsOpen || m_Pages.Count < 2)
                return;
            ShowPage((m_Page + direction + m_Pages.Count) % m_Pages.Count, animate: true);
            Select(FirstRow());
        }

        private void ShowPage(int index, bool animate)
        {
            m_Page = Mathf.Clamp(index, 0, Mathf.Max(0, m_Pages.Count - 1));
            for (int i = 0; i < m_Pages.Count; i++)
                m_Pages[i].gameObject.SetActive(i == m_Page);
            for (int i = 0; i < m_Tabs.Count; i++)
                m_Tabs[i].color = i == m_Page ? Superficial35Palette.White : Superficial35Palette.TextMuted;
            Relink();
            MoveUnderline(animate);
            m_LastFocus = null;

            if (!animate || m_Pages.Count == 0)
                return;
            // Rows re-enter with the menu stagger.
            var rows = m_Rows[m_Page];
            for (int i = 0; i < rows.Count; i++) {
                var group = rows[i].GetComponent<CanvasGroup>();
                var rect = rows[i].Rect;
                DOTween.Kill(rect);
                float restY = rect.anchoredPosition.y;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, restY - m_Juice.slideUp);
                group.alpha = 0f;
                group.DOFade(1f, m_Juice.partIn).SetDelay(i * m_Juice.stagger).SetEase(Ease.OutCubic).SetId(rect).SetUpdate(true);
                rect.DOAnchorPosY(restY, m_Juice.partIn).SetDelay(i * m_Juice.stagger).SetEase(Ease.OutCubic).SetId(rect).SetUpdate(true);
            }
        }

        private void MoveUnderline(bool animate)
        {
            if (m_Underline == null || m_Page >= m_Tabs.Count)
                return;
            var tab = m_Tabs[m_Page].rectTransform;
            var target = new Vector2(tab.anchoredPosition.x, m_Underline.anchoredPosition.y);
            var size = new Vector2(tab.sizeDelta.x, m_Juice.settingsTabUnderline);
            DOTween.Kill(m_Underline);
            if (!animate) {
                m_Underline.anchoredPosition = target;
                m_Underline.sizeDelta = size;
                return;
            }
            m_Underline.DOAnchorPos(target, m_Juice.partIn).SetEase(Ease.OutCubic).SetId(m_Underline).SetUpdate(true);
            m_Underline.DOSizeDelta(size, m_Juice.partIn).SetEase(Ease.OutCubic).SetId(m_Underline).SetUpdate(true);
        }

        private void ShowConfirm()
        {
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null)
                m_LastFocus = es.currentSelectedGameObject;
            m_Confirm.gameObject.SetActive(true);
            m_Confirm.SetAsLastSibling();
            DOTween.Kill(m_ConfirmGroup);
            m_ConfirmGroup.alpha = 0f;
            m_ConfirmGroup.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Confirm.gameObject);
            Select(m_ConfirmSave.gameObject);
        }

        private void HideConfirm(bool instant)
        {
            if (m_Confirm == null || !m_Confirm.gameObject.activeSelf)
                return;
            DOTween.Kill(m_ConfirmGroup);
            if (instant) {
                m_Confirm.gameObject.SetActive(false);
                return;
            }
            m_ConfirmGroup.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic).SetUpdate(true).SetLink(m_Confirm.gameObject)
                .OnComplete(() => m_Confirm.gameObject.SetActive(false));
        }

        private GameObject FirstRow() =>
            m_Page < m_Rows.Count && m_Rows[m_Page].Count > 0 ? m_Rows[m_Page][0].gameObject : null;

        private static void Select(GameObject target)
        {
            var es = EventSystem.current;
            if (es != null && target != null)
                es.SetSelectedGameObject(target);
        }

        // Rows wrap vertically; left/right is the value.
        private void Relink()
        {
            if (m_Page >= m_Rows.Count)
                return;
            var rows = m_Rows[m_Page];
            for (int i = 0; i < rows.Count; i++) {
                rows[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i - 1 + rows.Count) % rows.Count],
                    selectOnDown = rows[(i + 1) % rows.Count],
                };
            }
        }

        // ---------------------------------------------------------------- Building

        private void Build(RectTransform canvas)
        {
            var j = m_Juice;
            var topLeft = new Vector2(0f, 1f);
            m_Root = MainMenuController.CreateRect("Settings", canvas, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Root);
            m_Group = m_Root.gameObject.AddComponent<CanvasGroup>();

            // Title: the Cyan plate in the game title's place.
            string title = TextTables.Ui("Settings.Title").ToUpperForLocale();
            var plate = MainMenuController.CreateRect("Title Plate", m_Root, topLeft);
            MainMenuController.AddPlate(plate, Superficial35Palette.Primary, 1f, j.plateSprite);
            var titleText = MainMenuController.CreateText("Title", plate, j.headingFont, j.titleFontSize, Superficial35Palette.Black);
            MainMenuController.Stretch(titleText.rectTransform);
            titleText.text = title;
            var titleSize = titleText.GetPreferredValues(title, 4000f, 400f);
            plate.sizeDelta = new Vector2(titleSize.x, j.titleFontSize) + j.titlePadding * 2f;
            plate.anchoredPosition = j.titleOffset;
            AddPart(plate);

            // "Saved" confirmation where the tagline sits.
            m_Status = MainMenuController.CreateText("Status", m_Root, j.headingFont, j.subtitleFontSize, Superficial35Palette.Primary);
            var status = m_Status.rectTransform;
            MainMenuController.SetAnchors(status, topLeft);
            status.sizeDelta = new Vector2(600f, j.subtitleFontSize + 8f);
            status.anchoredPosition = j.titleOffset + new Vector2(j.titlePadding.x * 0.5f, -plate.sizeDelta.y - 14f);
            m_Status.alignment = TextAlignmentOptions.MidlineLeft;

            // Category strip.
            var strip = MainMenuController.CreateRect("Categories", m_Root, topLeft);
            strip.anchoredPosition = new Vector2(j.columnOffset.x, j.titleOffset.y - j.settingsTabsTop);
            strip.sizeDelta = new Vector2(j.settingsRowSize.x, j.settingsTabFontSize + 16f);
            float x = 0f;
            for (int i = 0; i < m_Categories.Count; i++) {
                int index = i;
                var tab = MainMenuController.CreateText(m_Categories[i].LabelKey, strip, j.headingFont, j.settingsTabFontSize, Superficial35Palette.TextMuted);
                tab.text = TextTables.Ui(m_Categories[i].LabelKey).ToUpperForLocale();
                tab.alignment = TextAlignmentOptions.MidlineLeft;
                tab.raycastTarget = true;
                var rect = tab.rectTransform;
                MainMenuController.SetAnchors(rect, topLeft);
                rect.sizeDelta = new Vector2(tab.preferredWidth, strip.sizeDelta.y);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += rect.sizeDelta.x + j.settingsTabSpacing;
                var click = tab.gameObject.AddComponent<Button>();
                click.transition = Selectable.Transition.None;
                click.navigation = new Navigation { mode = Navigation.Mode.None };
                click.onClick.AddListener(() => {
                    if (index != m_Page) {
                        ShowPage(index, animate: true);
                        Select(FirstRow());
                    }
                });
                m_Tabs.Add(tab);
            }
            m_Underline = MainMenuController.CreateRect("Underline", strip, topLeft);
            m_Underline.anchoredPosition = new Vector2(0f, -strip.sizeDelta.y - 2f);
            MainMenuController.AddPlate(m_Underline, Superficial35Palette.Primary, 1f, null);
            AddPart(strip);

            // Rows: one page per category in the menu column, built up front so switching costs nothing.
            var pages = MainMenuController.CreateRect("Pages", m_Root, topLeft);
            pages.anchoredPosition = strip.anchoredPosition - new Vector2(0f, strip.sizeDelta.y + j.settingsRowsTop);
            pages.sizeDelta = j.settingsRowSize;
            foreach (var category in m_Categories) {
                var page = MainMenuController.CreateRect(category.LabelKey, pages, topLeft);
                page.sizeDelta = j.settingsRowSize;
                var rows = new List<SettingRow>();
                for (int i = 0; i < category.Entries.Count; i++) {
                    var entry = category.Entries[i];
                    var host = MainMenuController.CreateRect(entry.Name, page, topLeft, new Vector2(0.5f, 0.5f));
                    host.anchoredPosition = new Vector2(j.settingsRowSize.x * 0.5f,
                        -(i * (j.settingsRowSize.y + j.settingsRowSpacing) + j.settingsRowSize.y * 0.5f));
                    host.gameObject.AddComponent<CanvasGroup>();
                    var row = SettingRowFactory.Add(host.gameObject, entry.Kind);
                    row.Build(j, entry, j.settingsRowSize);
                    row.ValueChanged += OnRowChanged;
                    row.Focused += r => m_LastFocus = r.gameObject;
                    rows.Add(row);
                }
                m_Pages.Add(page);
                m_Rows.Add(rows);
            }
            AddPart(pages);

            BuildHints();
            BuildConfirm();
            m_Root.gameObject.SetActive(false);
        }

        private void AddPart(RectTransform rect) => m_Parts.Add((rect, rect.gameObject.AddComponent<CanvasGroup>()));

        // Hint bar in the Back hint's place: [LB][RB] Category, [Y] Save, [X] Reset, [B] Back. Each is clickable.
        private void BuildHints()
        {
            if (m_HintTemplate == null)
                return;
            var template = (RectTransform)m_HintTemplate.transform;
            m_Hints = MainMenuController.CreateRect("Hints", m_Root, template.anchorMin, template.pivot);
            m_Hints.anchorMax = template.anchorMax;
            m_Hints.anchoredPosition = template.anchoredPosition;
            m_Hints.sizeDelta = new Vector2(2400f, template.sizeDelta.y);

            float x = 0f;
            if (m_Categories.Count > 1)
                x = AddHint("Settings.HintCategory", x, () => StepPage(1));
            x = AddHint("Settings.HintSave", x, () => Save(closeAfter: true));
            x = AddHint("Settings.HintReset", x, ResetCategory);
            AddHint("Settings.HintBack", x, Back);
        }

        private float AddHint(string key, float x, Action onClick)
        {
            var clone = UnityEngine.Object.Instantiate(m_HintTemplate.gameObject, m_Hints, false);
            clone.name = key;
            var rect = (RectTransform)clone.transform;
            rect.anchorMin = rect.anchorMax = rect.pivot = Vector2.zero;
            rect.anchoredPosition = new Vector2(x, 0f);
            var group = clone.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            var text = clone.GetComponent<TMP_Text>();
            var glyphs = clone.GetComponent<EventSystemGlyphText>();
            if (glyphs != null)
                glyphs.Template = TextTables.Ui(key);
            if (clone.TryGetComponent(out PromptClick prompt)) {
                prompt.Configure(PromptClick.Target.Event);
                prompt.OnClick.RemoveAllListeners();
                prompt.OnClick.AddListener(() => onClick());
            }
            text.ForceMeshUpdate();
            float width = text.preferredWidth;
            rect.sizeDelta = new Vector2(width, rect.sizeDelta.y);
            return x + width + m_Juice.settingsHintSpacing;
        }

        private void BuildConfirm()
        {
            var j = m_Juice;
            m_Confirm = MainMenuController.CreateRect("Confirm", m_Root, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Confirm);
            m_ConfirmGroup = m_Confirm.gameObject.AddComponent<CanvasGroup>();
            // Dim tinted to the context: the darkest swatch, never grey. No framed card, just the title plate and buttons.
            MainMenuController.AddPlate(m_Confirm, Superficial35Palette.Black, j.creditsDimAlpha, null).raycastTarget = true;

            string text = TextTables.Ui("Settings.Unsaved").ToUpperForLocale();
            var plate = MainMenuController.CreateRect("Heading Plate", m_Confirm, new Vector2(0.5f, 0.5f));
            MainMenuController.AddPlate(plate, Superficial35Palette.Primary, 1f, j.plateSprite);
            var heading = MainMenuController.CreateText("Heading", plate, j.headingFont, 56f, Superficial35Palette.Black);
            MainMenuController.Stretch(heading.rectTransform);
            heading.text = text;
            plate.sizeDelta = new Vector2(heading.GetPreferredValues(text, 2000f, 200f).x, 56f) + new Vector2(32f, 12f) * 2f;
            plate.anchoredPosition = new Vector2(0f, j.settingsConfirmButtonSize.y);

            m_ConfirmSave = MakeButton(m_Confirm, "Settings.SaveExit", OnConfirmSave);
            m_ConfirmDiscard = MakeButton(m_Confirm, "Settings.Discard", OnConfirmDiscard);
            float half = (j.settingsConfirmButtonSize.x + j.settingsRowSpacing) * 0.5f;
            m_ConfirmSave.Rect.anchoredPosition = new Vector2(-half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_ConfirmDiscard.Rect.anchoredPosition = new Vector2(half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_ConfirmSave.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = m_ConfirmDiscard };
            m_ConfirmDiscard.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = m_ConfirmSave };
            m_Confirm.gameObject.SetActive(false);
        }

        private MainMenuButton MakeButton(RectTransform parent, string labelKey, Action<MainMenuButton> onSubmit)
        {
            var j = m_Juice;
            var rect = MainMenuController.CreateRect(labelKey, parent, new Vector2(0.5f, 0.5f));
            rect.sizeDelta = j.settingsConfirmButtonSize;
            var plate = MainMenuController.AddPlate(rect, j.idle.background, j.idlePlateAlpha, j.plateSprite);
            plate.raycastTarget = true;
            var label = MainMenuController.CreateText("Label", rect, j.headingFont, j.settingsLabelSize, j.idle.foreground);
            MainMenuController.Stretch(label.rectTransform, 24f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.text = TextTables.Ui(labelKey).ToUpperForLocale();
            var button = rect.gameObject.AddComponent<MainMenuButton>();
            button.Init(j, plate, label, null);
            button.Submitted += onSubmit;
            return button;
        }
    }
}
