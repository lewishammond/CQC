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
using UnityEngine.InputSystem.Utilities;
using UnityEngine.UI;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// The settings screen, built in code from <see cref="SettingsSchema"/> (for <see cref="GameSettings"/> and the
    /// per-pad <see cref="PlayerControlSettings"/>) in the main menu's own visual language: a Cyan title plate where the
    /// game title sits, a category strip (LB/RB or click), then one <see cref="SettingRow"/> per widget field in the menu
    /// column. Edits apply live. Save (Y) writes the files, Reset (X) restores the category, Reset All (View) restores
    /// everything, and Back with unsaved edits asks Save / Discard. Display changes ask Keep / Revert with a countdown.
    /// </summary>
    internal sealed class SettingsPanel
    {
        private const string RebindPrefix = "rebind.";

        private sealed class Page
        {
            public string LabelKey;
            public int Order;
            public RectTransform Rect;
            public readonly List<(SettingEntry entry, ISettingTarget target)> Entries = new();
            public readonly List<SettingRow> Rows = new();
            public bool HasControls;
            public TMP_Text Note;
        }

        private readonly MainMenuJuice m_Juice;
        private readonly object m_TweenId = new();
        private readonly List<TMP_Text> m_Tabs = new();
        private readonly List<Page> m_Pages = new();
        private readonly List<(RectTransform rect, CanvasGroup group)> m_Parts = new();
        private readonly CanvasGroup m_HintTemplate;
        private readonly GameSettingsTarget m_GameTarget = new();
        private readonly PendingTarget m_Pending = new();
        private readonly ControlsTarget m_ControlsTarget = new();
        private readonly Dictionary<SettingEntry, object> m_Kept = new();
        private readonly HashSet<InputAction> m_EnabledByUs = new();

        private RectTransform m_Root;
        private CanvasGroup m_Group;
        private RectTransform m_Strip;
        private RectTransform m_Underline;
        private TMP_Text m_Status;
        private RectTransform m_Hints;
        private RectTransform m_PageHost;
        private RectTransform m_Viewport;
        private RectTransform m_ScrollTrack;

        // Right of the rows: what the focused setting does, and a live example when it has one.
        private RectTransform m_Side;
        private TMP_Text m_Description;
        private RectTransform m_PreviewFrame;
        private readonly Dictionary<string, SettingPreview> m_Previews = new();
        private SettingPreview m_ActivePreview;
        private GameObject m_SideFor;
        private RectTransform m_ScrollThumb;
        private float m_Scroll;
        private readonly Vector3[] m_Corners = new Vector3[4];
        private int m_Page;
        private GameObject m_LastFocus;
        private InputAction m_SaveAction, m_ResetAction, m_ResetAllAction, m_NextAction, m_PreviousAction, m_NavigateAction;
        private InputActionAsset m_UiAsset;
        private IDisposable m_AnyButton;

        // Prompt (unsaved changes, keep display change, reset confirm).
        private RectTransform m_Prompt;
        private CanvasGroup m_PromptGroup;
        private RectTransform m_PromptPlate;
        private TMP_Text m_PromptHeading;
        private MainMenuButton m_PromptLeft, m_PromptRight;
        private TMP_Text m_PromptLeftLabel, m_PromptRightLabel;
        private Action m_OnPromptLeft, m_OnPromptRight, m_OnPromptBack;
        private string m_PromptKey;
        private float m_PromptDeadline;
        private int m_PromptShownSeconds;

        private RebindPage m_Rebind;

        /// <summary>Raised once the screen starts closing.</summary>
        public event Action Closed;

        public bool IsOpen { get; private set; }
        private bool PromptOpen => m_Prompt != null && m_Prompt.gameObject.activeSelf;
        private bool RebindOpen => m_Rebind != null && m_Rebind.IsOpen;

        /// <param name="hintTemplate">The menu's Back hint; cloned for this screen's prompts so they share its glyph setup.</param>
        public SettingsPanel(MainMenuJuice juice, RectTransform canvas, CanvasGroup hintTemplate)
        {
            m_Juice = juice;
            m_HintTemplate = hintTemplate;
            CollectPages();
            Build(canvas);
        }

        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            _ = GameSettingsHub.LoadAsync();
            _ = ControlProfiles.LoadAsync();
            m_ControlsTarget.EditingDefault = true;
            RememberKept();
            RefreshRows();
            m_Root.gameObject.SetActive(true);
            m_Root.SetAsLastSibling();
            HidePrompt(instant: true);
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
                rect.anchoredPosition = rest - new Vector2(0f, m_Juice.SlideUp);
                group.alpha = 0f;
                float at = i * m_Juice.stagger;
                seq.Insert(at, group.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic));
                seq.Insert(at, rect.DOAnchorPosY(rest.y, m_Juice.partIn).SetEase(Ease.OutCubic));
            }
            Select(FirstRow());
        }

        /// <summary>Cancel / Back: closes the prompt or rebind page, asks to save, or closes.</summary>
        public void Back()
        {
            if (!IsOpen)
                return;
            if (PromptOpen) {
                var back = m_OnPromptBack;
                HidePrompt(instant: false);
                back?.Invoke();
                return;
            }
            if (RebindOpen) {
                if (!m_Rebind.Listening)
                    CloseRebind();
                return;
            }
            if (GameSettingsHub.IsDirty || ControlProfiles.IsDirty) {
                ShowPrompt("Settings.Unsaved", "Settings.SaveExit", "Settings.Discard",
                    () => Save(closeAfter: true), () => { Revert(); Close(); }, () => Select(m_LastFocus));
                return;
            }
            Close();
        }

        /// <summary>Keeps a selection alive for pads and runs the keep countdown (call every frame while open).</summary>
        public void Tick()
        {
            if (IsOpen) {
                // Something in the menu stack can switch UI-map actions off after Open; keep ours live while open.
                KeepEnabled(m_SaveAction);
                KeepEnabled(m_ResetAction);
                KeepEnabled(m_ResetAllAction);
                KeepEnabled(m_NextAction);
                KeepEnabled(m_PreviousAction);
                TickPromptCountdown();
                m_Rebind?.Tick();
                TickScroll();
            }
            var es = EventSystem.current;
            if (!IsOpen || es == null || es.currentSelectedGameObject != null || (RebindOpen && m_Rebind.Listening))
                return;
            if (PromptOpen)
                Select(m_PromptLeft.gameObject);
            else if (RebindOpen)
                Select(m_Rebind.FirstRow());
            else
                Select(m_LastFocus != null && m_LastFocus.activeInHierarchy ? m_LastFocus : FirstRow());
        }

        /// <summary>The device that last drove the menu (picks the glyph style on the rebind page).</summary>
        internal InputDevice LastDevice { get; private set; }

        /// <summary>The glyph catalog the hint bar uses, for binding glyphs.</summary>
        internal InputGlyphCatalog GlyphCatalog =>
            m_HintTemplate != null && m_HintTemplate.TryGetComponent(out EventSystemGlyphText glyphs) ? glyphs.Catalog : null;

        // Room either side of the rows so selection bounce and arrows aren't clipped.
        private const float k_ViewportPad = 40f;

        // Fits the viewport between the category strip and the hint bar, then eases the rows so the selected one
        // is fully inside it.
        private void TickScroll()
        {
            if (m_Viewport == null)
                return;
            float scale = m_Root.lossyScale.y;
            if (scale <= 0f)
                return;
            m_Viewport.GetWorldCorners(m_Corners);
            float top = m_Corners[1].y;
            float bottom;
            if (m_Hints != null && m_Hints.childCount > 0) {
                ((RectTransform)m_Hints.GetChild(0)).GetWorldCorners(m_Corners);
                bottom = m_Corners[1].y;
            } else {
                m_Root.GetWorldCorners(m_Corners);
                bottom = m_Corners[0].y;
            }
            float height = Mathf.Max(m_Juice.settingsRowSize.y, (top - bottom) / scale - m_Juice.settingsRowsBottom);
            m_Viewport.sizeDelta = new Vector2(m_Viewport.sizeDelta.x, height);

            var selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            if (selected != null && selected.transform.IsChildOf(m_PageHost)) {
                // Row hosts are direct children of a page; their y is the row centre, negative down from the top.
                var row = selected.transform;
                while (row.parent != null && row.parent.parent != m_PageHost)
                    row = row.parent;
                if (row.parent != null) {
                    float half = m_Juice.settingsRowSize.y * 0.5f + m_Juice.settingsRowSpacing;
                    float rowTop = -((RectTransform)row).anchoredPosition.y - half;
                    float rowBottom = rowTop + half * 2f;
                    float target = m_Scroll;
                    if (rowTop < target)
                        target = Mathf.Max(0f, rowTop);
                    else if (rowBottom > target + height)
                        target = rowBottom - height;
                    m_Scroll = Mathf.Lerp(m_Scroll, target,
                        1f - Mathf.Exp(-m_Juice.settingsScrollSharpness * Time.unscaledDeltaTime));
                    if (Mathf.Abs(m_Scroll - target) < 0.5f)
                        m_Scroll = target;
                }
            }
            m_PageHost.anchoredPosition = new Vector2(k_ViewportPad, m_Scroll);
            UpdateScrollBar(height);
            UpdateSide(selected);
        }

        private void UpdateSide(GameObject selected)
        {
            if (m_Side == null)
                return;
            if (selected != m_SideFor) {
                m_SideFor = selected;
                var row = selected != null ? selected.GetComponent<SettingRow>() : null;
                string key = row == null ? null
                    : row.Setting != null ? row.Setting.LabelKey + ".Desc"
                    : row is ControlsProfileRow ? "Settings.Profile.Desc"
                    : row is ApplyPendingRow ? "Settings.ApplyDisplay.Desc"
                    : row is BindingRow ? "Settings.Bind.Desc"
                    : null;
                m_Description.text = key != null ? TextTables.Ui(key) : string.Empty;
                if (row != null && row.Target is PendingTarget && m_Pending.AnyPending)
                    m_Description.text += "\n\n<color=#" + ColorUtility.ToHtmlStringRGB(Superficial35Palette.Gold) + ">" +
                                          TextTables.Ui("Settings.PendingNote") + "</color>";
                m_Description.gameObject.SetActive(key != null);

                var preview = row != null && row.Setting != null ? PreviewFor(row.Setting.Name) : null;
                if (preview != m_ActivePreview) {
                    m_ActivePreview?.SetVisible(false);
                    m_ActivePreview = preview;
                    m_ActivePreview?.SetVisible(true);
                }
                m_PreviewFrame.parent.gameObject.SetActive(preview != null);
                m_Description.ForceMeshUpdate();
                float textHeight = key != null ? m_Description.GetPreferredValues(m_Description.text, m_Juice.settingsSideWidth, 2000f).y : 0f;
                ((RectTransform)m_PreviewFrame.parent).anchoredPosition = new Vector2(0f, -(textHeight + (key != null ? 24f : 0f)));
            }
            m_ActivePreview?.Tick(Time.unscaledDeltaTime);
        }

        private SettingPreview PreviewFor(string field)
        {
            if (m_Previews.TryGetValue(field, out var preview))
                return preview;
            preview = SettingPreview.For(field);
            preview?.Build(m_PreviewFrame, m_Juice);
            m_Previews[field] = preview;
            return preview;
        }

        // A thin track right of the rows, shown only when the page is taller than the viewport.
        private void UpdateScrollBar(float height)
        {
            if (m_ScrollTrack == null)
                return;
            float content = ContentHeight();
            bool show = content > height + 1f;
            m_ScrollTrack.gameObject.SetActive(show);
            if (!show)
                return;
            m_ScrollTrack.sizeDelta = new Vector2(m_Juice.settingsScrollBarWidth, height);
            float thumb = Mathf.Max(m_Juice.settingsScrollBarWidth * 4f, height * height / content);
            float travel = height - thumb;
            float t = Mathf.Clamp01(m_Scroll / (content - height));
            m_ScrollThumb.sizeDelta = new Vector2(m_Juice.settingsScrollBarWidth, thumb);
            m_ScrollThumb.anchoredPosition = new Vector2(0f, -travel * t);
        }

        private float ContentHeight()
        {
            // The active page (or the rebind page) is the one child of the page host that is showing.
            int rows = 0;
            for (int i = 0; i < m_PageHost.childCount; i++) {
                var page = m_PageHost.GetChild(i);
                if (page.gameObject.activeSelf)
                    rows = Mathf.Max(rows, page.childCount);
            }
            return rows * (m_Juice.settingsRowSize.y + m_Juice.settingsRowSpacing) - m_Juice.settingsRowSpacing;
        }

        public void Dispose()
        {
            BindInput(false);
            m_Rebind?.Dispose();
            DOTween.Kill(m_TweenId);
        }

        private void Close()
        {
            IsOpen = false;
            if (RebindOpen)
                m_Rebind.Close();
            BindInput(false);
            DOTween.Kill(m_TweenId);
            m_Group.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic).SetId(m_TweenId).SetUpdate(true)
                .OnComplete(() => m_Root.gameObject.SetActive(false));
            Closed?.Invoke();
        }

        // ---------------------------------------------------------------- Pages

        // One page per category, merged across the settings classes (GameSettings' and the pad controls' Controls rows
        // share a tab). Pages sort by category order.
        private void CollectPages()
        {
            var byKey = new Dictionary<string, Page>();
            Add(SettingsSchema.For<GameSettings>(), m_GameTarget, false);
            Add(SettingsSchema.For<PlayerControlSettings>(), m_ControlsTarget, true);
            m_Pages.Sort((a, b) => a.Order.CompareTo(b.Order));

            void Add(IReadOnlyList<SettingCategory> categories, ISettingTarget target, bool controls)
            {
                foreach (var category in categories) {
                    if (!byKey.TryGetValue(category.LabelKey, out var page)) {
                        page = new Page { LabelKey = category.LabelKey, Order = category.Order };
                        byKey.Add(category.LabelKey, page);
                        m_Pages.Add(page);
                    }
                    page.Order = Mathf.Min(page.Order, category.Order);
                    page.HasControls |= controls;
                    if (controls)
                        page.Entries.Add((null, target)); // the controller strip heads the per-controller rows
                    bool pending = false;
                    foreach (var entry in category.Entries) {
                        if (entry.RequiresConfirm) {
                            m_Pending.Track(entry);
                            page.Entries.Add((entry, m_Pending));
                            pending = true;
                            continue;
                        }
                        if (pending) {
                            page.Entries.Add((null, m_Pending)); // Apply, right after the display rows
                            pending = false;
                        }
                        page.Entries.Add((entry, target));
                    }
                    if (pending)
                        page.Entries.Add((null, m_Pending));
                }
            }
        }

        private Page Current => m_Page < m_Pages.Count ? m_Pages[m_Page] : null;

        private void RefreshRows()
        {
            foreach (var page in m_Pages) {
                foreach (var row in page.Rows)
                    row.Refresh();
                if (page.Note != null)
                    page.Note.text = ControlsProfileRow.NoteFor(m_ControlsTarget);
            }
        }

        private void StepPage(int direction)
        {
            if (!IsOpen || RebindOpen || m_Pages.Count < 2)
                return;
            ShowPage((m_Page + direction + m_Pages.Count) % m_Pages.Count, animate: true);
            Select(FirstRow());
        }

        private void ShowPage(int index, bool animate)
        {
            m_Scroll = 0f;
            m_Page = Mathf.Clamp(index, 0, Mathf.Max(0, m_Pages.Count - 1));
            for (int i = 0; i < m_Pages.Count; i++)
                m_Pages[i].Rect.gameObject.SetActive(i == m_Page);
            for (int i = 0; i < m_Tabs.Count; i++)
                m_Tabs[i].color = i == m_Page ? Superficial35Palette.White : Superficial35Palette.TextMuted;
            Relink(Current?.Rows);
            MoveUnderline(animate);
            m_LastFocus = null;
            if (animate && Current != null)
                StaggerIn(Current.Rows);
        }

        /// <summary>Rows re-enter with the menu stagger.</summary>
        internal void StaggerIn(IReadOnlyList<SettingRow> rows)
        {
            for (int i = 0; i < rows.Count; i++) {
                var group = rows[i].GetComponent<CanvasGroup>();
                var rect = rows[i].Rect;
                DOTween.Kill(rect);
                float restY = rect.anchoredPosition.y;
                rect.anchoredPosition = new Vector2(rect.anchoredPosition.x, restY - m_Juice.SlideUp);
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

        private GameObject FirstRow() => Current != null && Current.Rows.Count > 0 ? Current.Rows[0].gameObject : null;

        internal static void Select(GameObject target)
        {
            var es = EventSystem.current;
            if (es != null && target != null)
                es.SetSelectedGameObject(target);
        }

        /// <summary>Rows wrap vertically; left/right is the value.</summary>
        internal static void Relink(IReadOnlyList<SettingRow> rows)
        {
            if (rows == null)
                return;
            for (int i = 0; i < rows.Count; i++) {
                rows[i].navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = rows[(i - 1 + rows.Count) % rows.Count],
                    selectOnDown = rows[(i + 1) % rows.Count],
                };
            }
        }

        // ---------------------------------------------------------------- Input

        private void BindInput(bool bind)
        {
            if (bind && m_SaveAction == null) {
                var es = EventSystem.current;
                var module = es != null ? es.GetComponent<InputSystemUIInputModule>() : null;
                m_UiAsset = module != null ? module.actionsAsset : null;
                if (m_UiAsset != null) {
                    m_SaveAction = m_UiAsset.FindAction("UI/Save");
                    m_ResetAction = m_UiAsset.FindAction("UI/ResetRules");
                    m_ResetAllAction = m_UiAsset.FindAction("UI/Remove");
                    m_NextAction = m_UiAsset.FindAction("UI/NextTab");
                    m_PreviousAction = m_UiAsset.FindAction("UI/PreviousTab");
                    m_NavigateAction = m_UiAsset.FindAction("UI/Navigate");
                }
            }
            Hook(m_SaveAction, OnSaveInput, bind);
            Hook(m_ResetAction, OnResetInput, bind);
            Hook(m_ResetAllAction, OnResetAllInput, bind);
            Hook(m_NextAction, OnNextInput, bind);
            Hook(m_PreviousAction, OnPreviousInput, bind);
            if (m_NavigateAction != null) {
                m_NavigateAction.performed -= OnAnyInput;
                if (bind)
                    m_NavigateAction.performed += OnAnyInput;
            }
            m_AnyButton?.Dispose();
            m_AnyButton = bind ? InputSystem.onAnyButtonPress.Call(control => UseDevice(control.device)) : null;
        }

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

        private bool Blocked => PromptOpen || (RebindOpen && m_Rebind.Listening);

        private void OnSaveInput(InputAction.CallbackContext _) { if (!Blocked) Save(closeAfter: true); }
        private void OnResetInput(InputAction.CallbackContext _) { if (!Blocked) ResetCategory(); }
        private void OnResetAllInput(InputAction.CallbackContext _) { if (!Blocked) ResetAll(); }
        private void OnNextInput(InputAction.CallbackContext _) { if (!Blocked) StepPage(1); }
        private void OnPreviousInput(InputAction.CallbackContext _) { if (!Blocked) StepPage(-1); }
        private void OnAnyInput(InputAction.CallbackContext context) => UseDevice(context.control?.device);

        // The device driving the menu picks the glyph style on the rebind page.
        private void UseDevice(InputDevice device)
        {
            if (!IsOpen || device == null)
                return;
            if (device != LastDevice) {
                LastDevice = device;
                m_Rebind?.RefreshRows();
            }
        }

        // ---------------------------------------------------------------- Actions

        private async void Save(bool closeAfter)
        {
            if (!IsOpen)
                return;
            await GameSettingsHub.SaveAsync();
            await ControlProfiles.SaveAsync();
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

        private static void Revert()
        {
            GameSettingsHub.Revert();
            ControlProfiles.Revert();
        }

        // Reset (X): the page's settings back to their defaults. The controls rows reset what is being edited (the
        // default controls, or this pad back to the default), after a confirm because rebinds are easy to lose.
        private void ResetCategory()
        {
            if (!IsOpen)
                return;
            if (RebindOpen) {
                m_Rebind.ResetSelected();
                return;
            }
            var page = Current;
            if (page == null)
                return;
            if (page.HasControls) {
                ShowPrompt("Settings.ResetControlsPrompt", "Settings.Reset", "Settings.Cancel",
                    () => { ResetGameEntries(page); m_ControlsTarget.Reset(); AfterReset(); }, ReturnFocus, ReturnFocus);
                return;
            }
            ResetGameEntries(page);
            AfterReset();
        }

        // Reset All (View / Delete): every setting and the controls being edited, after a confirm.
        private void ResetAll()
        {
            if (!IsOpen)
                return;
            if (RebindOpen) {
                ShowPrompt("Settings.ResetBindingsPrompt", "Settings.Reset", "Settings.Cancel",
                    () => { m_Rebind.ResetAll(); m_Rebind.SelectLast(); }, m_Rebind.SelectLast, m_Rebind.SelectLast);
                return;
            }
            ShowPrompt("Settings.ResetAllPrompt", "Settings.Reset", "Settings.Cancel", () => {
                var current = GameSettingsHub.Current;
                var defaults = GameSettingsHub.Defaults();
                foreach (var category in SettingsSchema.For<GameSettings>())
                    foreach (var entry in category.Entries)
                        entry.SetValue(current, entry.GetValue(defaults));
                m_ControlsTarget.Reset();
                AfterReset();
            }, ReturnFocus, ReturnFocus);
        }

        private static void ResetGameEntries(Page page)
        {
            var current = GameSettingsHub.Current;
            var defaults = GameSettingsHub.Defaults();
            foreach (var (entry, target) in page.Entries)
                if (entry != null && entry.Owner == typeof(GameSettings))
                    entry.SetValue(current, entry.GetValue(defaults));
        }

        private void AfterReset()
        {
            GameSettingsHub.Apply(GameSettingsHub.Current);
            ControlProfiles.NotifyChanged();
            RememberKept();
            RefreshRows();
            ReturnFocus();
        }

        private void ReturnFocus() => Select(m_LastFocus != null ? m_LastFocus : FirstRow());

        private void OnRowChanged(SettingRow row)
        {
            row.Target.Apply();
            // Applying can change other values (a quality preset sets the detail rows), so re-read every row.
            RefreshRows();
            if (row.Target is PendingTarget)
                m_SideFor = null; // the description gains / loses its "not applied yet" line
        }

        // Apply display changes: put the pending values on screen, then Keep / Revert with the auto-revert countdown.
        private void ApplyPending()
        {
            if (!m_Pending.AnyPending)
                return;
            var old = m_Pending.Commit();
            GameSettingsHub.Apply(GameSettingsHub.Current);
            RefreshRows();
            ShowPrompt("Settings.KeepPrompt", "Settings.Keep", "Settings.Revert",
                () => { RememberKept(); RefreshRows(); m_SideFor = null; ReturnFocus(); },
                () => RevertPending(old),
                () => RevertPending(old),
                m_Juice.settingsKeepSeconds);
        }

        private void RevertPending(Dictionary<SettingEntry, object> old)
        {
            foreach (var pair in old)
                pair.Key.SetValue(GameSettingsHub.Current, pair.Value);
            GameSettingsHub.Apply(GameSettingsHub.Current);
            m_Pending.Sync();
            RefreshRows();
            m_SideFor = null;
            ReturnFocus();
        }

        // The values a Keep / Revert prompt goes back to.
        private void RememberKept()
        {
            m_Pending.Sync();
            m_Kept.Clear();
            foreach (var page in m_Pages)
                foreach (var (entry, target) in page.Entries)
                    if (entry != null && entry.RequiresConfirm)
                        m_Kept[entry] = entry.GetValue(target.Read());
        }

        private void OnRowActivated(SettingRow row)
        {
            if (row is ApplyPendingRow) {
                ApplyPending();
                return;
            }
            var action = row.Setting?.Widget as SettingActionAttribute;
            if (action == null || !action.ActionId.StartsWith(RebindPrefix, StringComparison.Ordinal))
                return;
            m_Rebind ??= new RebindPage(this, m_Juice, m_PageHost);
            string scheme = action.ActionId.Substring(RebindPrefix.Length);
            if (!m_Rebind.Open(m_UiAsset, scheme, row.Setting, row.Target))
                return;
            m_LastFocus = row.gameObject;
            Current?.Rect.gameObject.SetActive(false);
            m_Strip.gameObject.SetActive(false);
        }

        private void CloseRebind()
        {
            m_Rebind.Close();
            m_Strip.gameObject.SetActive(true);
            Current?.Rect.gameObject.SetActive(true);
            RefreshRows();
            ReturnFocus();
        }

        // ---------------------------------------------------------------- Prompt

        internal void ShowPrompt(string headingKey, string leftKey, string rightKey, Action onLeft, Action onRight, Action onBack, float countdown = 0f)
        {
            var es = EventSystem.current;
            if (es != null && es.currentSelectedGameObject != null && !PromptOpen)
                m_LastFocus = RebindOpen ? m_LastFocus : es.currentSelectedGameObject;
            m_PromptKey = headingKey;
            m_OnPromptLeft = onLeft;
            m_OnPromptRight = onRight;
            m_OnPromptBack = onBack;
            m_PromptDeadline = countdown > 0f ? Time.unscaledTime + countdown : 0f;
            m_PromptShownSeconds = -1;
            m_PromptLeftLabel.text = TextTables.Ui(leftKey).ToUpperForLocale();
            m_PromptRightLabel.text = TextTables.Ui(rightKey).ToUpperForLocale();
            SetPromptHeading(countdown > 0f ? Mathf.CeilToInt(countdown) : -1);

            m_Prompt.gameObject.SetActive(true);
            m_Prompt.SetAsLastSibling();
            DOTween.Kill(m_PromptGroup);
            m_PromptGroup.alpha = 0f;
            m_PromptGroup.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Prompt.gameObject);
            Select(m_PromptLeft.gameObject);
        }

        private void SetPromptHeading(int seconds)
        {
            if (seconds == m_PromptShownSeconds && seconds >= 0)
                return;
            m_PromptShownSeconds = seconds;
            string text = (seconds >= 0 ? TextTables.Ui(m_PromptKey, seconds) : TextTables.Ui(m_PromptKey)).ToUpperForLocale();
            m_PromptHeading.text = text;
            m_PromptPlate.sizeDelta = new Vector2(m_PromptHeading.GetPreferredValues(text, 2000f, 200f).x, 56f) + new Vector2(32f, 12f) * 2f;
        }

        private void TickPromptCountdown()
        {
            if (!PromptOpen || m_PromptDeadline <= 0f)
                return;
            float left = m_PromptDeadline - Time.unscaledTime;
            if (left > 0f) {
                SetPromptHeading(Mathf.CeilToInt(left));
                return;
            }
            var timeout = m_OnPromptRight;
            HidePrompt(instant: false);
            timeout?.Invoke();
        }

        private void HidePrompt(bool instant)
        {
            m_PromptDeadline = 0f;
            if (m_Prompt == null || !m_Prompt.gameObject.activeSelf)
                return;
            DOTween.Kill(m_PromptGroup);
            if (instant) {
                m_Prompt.gameObject.SetActive(false);
                return;
            }
            m_PromptGroup.DOFade(0f, m_Juice.partOut).SetEase(Ease.InCubic).SetUpdate(true).SetLink(m_Prompt.gameObject)
                .OnComplete(() => m_Prompt.gameObject.SetActive(false));
        }

        private void OnPromptButton(bool left)
        {
            var action = left ? m_OnPromptLeft : m_OnPromptRight;
            HidePrompt(instant: false);
            action?.Invoke();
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
            plate.anchoredPosition = j.settingsTitleOffset;
            AddPart(plate);

            // "Saved" confirmation where the tagline sits.
            m_Status = MainMenuController.CreateText("Status", m_Root, j.headingFont, j.subtitleFontSize, Superficial35Palette.Primary);
            var status = m_Status.rectTransform;
            MainMenuController.SetAnchors(status, topLeft);
            status.sizeDelta = new Vector2(600f, j.subtitleFontSize + 8f);
            status.anchoredPosition = j.settingsTitleOffset + new Vector2(j.titlePadding.x * 0.5f, -plate.sizeDelta.y - 14f);
            m_Status.alignment = TextAlignmentOptions.MidlineLeft;

            // Category strip.
            m_Strip = MainMenuController.CreateRect("Categories", m_Root, topLeft);
            m_Strip.anchoredPosition = new Vector2(j.columnOffset.x, j.settingsTitleOffset.y - j.settingsTabsTop);
            m_Strip.sizeDelta = new Vector2(j.settingsRowSize.x, j.settingsTabFontSize + 16f);
            float x = 0f;
            for (int i = 0; i < m_Pages.Count; i++) {
                int index = i;
                var tab = MainMenuController.CreateText(m_Pages[i].LabelKey, m_Strip, j.headingFont, j.settingsTabFontSize, Superficial35Palette.TextMuted);
                tab.text = TextTables.Ui(m_Pages[i].LabelKey).ToUpperForLocale();
                tab.alignment = TextAlignmentOptions.MidlineLeft;
                tab.raycastTarget = true;
                var rect = tab.rectTransform;
                MainMenuController.SetAnchors(rect, topLeft);
                rect.sizeDelta = new Vector2(tab.preferredWidth, m_Strip.sizeDelta.y);
                rect.anchoredPosition = new Vector2(x, 0f);
                x += rect.sizeDelta.x + j.settingsTabSpacing;
                var click = tab.gameObject.AddComponent<Button>();
                click.transition = Selectable.Transition.None;
                click.navigation = new Navigation { mode = Navigation.Mode.None };
                click.onClick.AddListener(() => {
                    if (index != m_Page && !Blocked && !RebindOpen) {
                        ShowPage(index, animate: true);
                        Select(FirstRow());
                    }
                });
                m_Tabs.Add(tab);
            }
            if (m_Pages.Count > 1 && m_HintTemplate != null) {
                AddTabPrompt("Settings.TabPrevious", -1, new Vector2(-j.settingsTabPromptGap, 0f), Vector2.right);
                AddTabPrompt("Settings.TabNext", 1, new Vector2(x - j.settingsTabSpacing + j.settingsTabPromptGap, 0f), Vector2.zero);
            }
            m_Underline = MainMenuController.CreateRect("Underline", m_Strip, topLeft);
            m_Underline.anchoredPosition = new Vector2(0f, -m_Strip.sizeDelta.y - 2f);
            MainMenuController.AddPlate(m_Underline, Superficial35Palette.Primary, 1f, null);
            AddPart(m_Strip);

            // Rows: one page per category in the menu column, built up front so switching costs nothing.
            // The rows sit in a clipped viewport that ends above the hint bar; long pages scroll to the selection.
            m_Viewport = MainMenuController.CreateRect("Viewport", m_Root, topLeft);
            m_Viewport.anchoredPosition = m_Strip.anchoredPosition - new Vector2(k_ViewportPad, m_Strip.sizeDelta.y + j.settingsRowsTop);
            m_Viewport.sizeDelta = j.settingsRowSize + new Vector2(k_ViewportPad * 2f, 0f);
            m_Viewport.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
            m_ScrollTrack = MainMenuController.CreateRect("ScrollBar", m_Root, topLeft);
            m_ScrollTrack.anchoredPosition = m_Viewport.anchoredPosition +
                new Vector2(k_ViewportPad + j.settingsRowSize.x + j.settingsScrollBarGap, 0f);
            var track = MainMenuController.AddPlate(m_ScrollTrack, Superficial35Palette.Ink, 1f, null);
            track.raycastTarget = false;
            m_ScrollThumb = MainMenuController.CreateRect("Thumb", m_ScrollTrack, topLeft);
            MainMenuController.AddPlate(m_ScrollThumb, Superficial35Palette.Primary, 1f, null).raycastTarget = false;
            m_ScrollTrack.gameObject.SetActive(false);
            AddPart(m_ScrollTrack);
            BuildSide(topLeft);
            m_PageHost = MainMenuController.CreateRect("Pages", m_Viewport, topLeft);
            m_PageHost.anchoredPosition = new Vector2(k_ViewportPad, 0f);
            m_PageHost.sizeDelta = j.settingsRowSize;
            foreach (var page in m_Pages) {
                page.Rect = MainMenuController.CreateRect(page.LabelKey, m_PageHost, topLeft);
                page.Rect.sizeDelta = j.settingsRowSize;
                int slot = 0;
                for (int i = 0; i < page.Entries.Count; i++) {
                    var (entry, target) = page.Entries[i];
                    var row = AddRow(page.Rect, slot++, entry != null ? entry.Name : "Profile", entry, target);
                    page.Rows.Add(row);
                    if (entry == null && target is ControlsTarget)
                        page.Note = AddNote(page.Rect, slot++);
                }
            }
            AddPart(m_Viewport);

            BuildHints();
            BuildPrompt();
            m_Root.gameObject.SetActive(false);
        }

        // A muted line in a row slot, explaining the controller strip above it.
        private TMP_Text AddNote(RectTransform parent, int index)
        {
            var j = m_Juice;
            var note = MainMenuController.CreateText("Note", parent, j.headingFont, j.settingsLabelSize * 0.8f, Superficial35Palette.TextMuted);
            var rect = note.rectTransform;
            MainMenuController.SetAnchors(rect, new Vector2(0f, 1f));
            rect.pivot = new Vector2(0f, 0.5f);
            rect.sizeDelta = j.settingsRowSize;
            rect.anchoredPosition = new Vector2(j.buttonTextInset, -(index * (j.settingsRowSize.y + j.settingsRowSpacing) + j.settingsRowSize.y * 0.5f));
            note.alignment = TextAlignmentOptions.MidlineLeft;
            note.raycastTarget = false;
            return note;
        }

        // The description / example column in the empty space right of the rows.
        private void BuildSide(Vector2 topLeft)
        {
            var j = m_Juice;
            m_Side = MainMenuController.CreateRect("Side", m_Root, topLeft);
            m_Side.anchoredPosition = m_ScrollTrack.anchoredPosition + new Vector2(j.settingsScrollBarWidth + j.settingsSideGap, 0f);
            m_Side.sizeDelta = new Vector2(j.settingsSideWidth, 800f);

            m_Description = MainMenuController.CreateText("Description", m_Side, j.headingFont, j.settingsDescriptionSize, Superficial35Palette.Text);
            var text = m_Description.rectTransform;
            MainMenuController.SetAnchors(text, topLeft);
            text.pivot = topLeft;
            text.sizeDelta = new Vector2(j.settingsSideWidth, 300f);
            m_Description.alignment = TextAlignmentOptions.TopLeft;
            m_Description.textWrappingMode = TextWrappingModes.Normal;
            m_Description.raycastTarget = false;

            // Live examples play in a clipped 16:9 box with an Ink back and a Cyan edge.
            m_PreviewFrame = MainMenuController.CreateRect("Preview", m_Side, topLeft);
            m_PreviewFrame.pivot = topLeft;
            m_PreviewFrame.sizeDelta = new Vector2(j.settingsSideWidth, j.settingsPreviewHeight);
            MainMenuController.AddPlate(m_PreviewFrame, Superficial35Palette.Primary, 1f, null).raycastTarget = false;
            var inner = MainMenuController.CreateRect("Inner", m_PreviewFrame, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(inner, 4f);
            MainMenuController.AddPlate(inner, Superficial35Palette.Ink, 1f, null).raycastTarget = false;
            inner.gameObject.AddComponent<RectMask2D>();
            m_PreviewFrame = inner;
            m_PreviewFrame.parent.gameObject.SetActive(false);
            AddPart(m_Side);
        }

        /// <summary>Adds a row at <paramref name="index"/> in the column under <paramref name="parent"/>.</summary>
        internal SettingRow AddRow(RectTransform parent, int index, string name, SettingEntry entry, ISettingTarget target,
            Func<GameObject, SettingRow> create = null, string labelKey = null)
        {
            var j = m_Juice;
            var host = MainMenuController.CreateRect(name, parent, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            host.anchoredPosition = new Vector2(j.settingsRowSize.x * 0.5f,
                -(index * (j.settingsRowSize.y + j.settingsRowSpacing) + j.settingsRowSize.y * 0.5f));
            host.gameObject.AddComponent<CanvasGroup>();
            SettingRow row;
            if (create != null)
                row = create(host.gameObject);
            else if (entry == null && target is PendingTarget) {
                row = host.gameObject.AddComponent<ApplyPendingRow>();
                labelKey = "Settings.ApplyDisplay";
            } else if (entry == null) {
                row = host.gameObject.AddComponent<ControlsProfileRow>();
                labelKey = "Settings.Profile";
            } else
                row = SettingRowFactory.Add(host.gameObject, entry.Kind);
            row.Build(j, entry, target, j.settingsRowSize, labelKey);
            row.ValueChanged += OnRowChanged;
            row.Activated += OnRowActivated;
            if (row is ActionSettingRow)
                row.UsePrompt(CreateHint((RectTransform)row.transform.Find("Value"), "Settings.OpenPrompt", row.Press));
            else if (row is ApplyPendingRow)
                row.UsePrompt(CreateHint((RectTransform)row.transform.Find("Value"), "Settings.ApplyPrompt", row.Press));
            row.Focused += r => { if (!RebindOpen) m_LastFocus = r.gameObject; };
            return row;
        }

        private void AddPart(RectTransform rect) => m_Parts.Add((rect, rect.gameObject.AddComponent<CanvasGroup>()));

        // Hint bar in the Back hint's place: [LB][RB] Category, [Y] Save, [X] Reset, [View] Reset All, [B] Back.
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
            x = AddHint("Settings.HintSave", x, () => { if (!Blocked) Save(closeAfter: true); });
            x = AddHint("Settings.HintReset", x, () => { if (!Blocked) ResetCategory(); });
            x = AddHint("Settings.HintResetAll", x, () => { if (!Blocked) ResetAll(); });
            AddHint("Settings.HintBack", x, Back);
        }

        // A bumper prompt beside the category strip (LB left of the first tab, RB right of the last), clickable.
        private void AddTabPrompt(string key, int direction, Vector2 position, Vector2 pivot)
        {
            var clone = UnityEngine.Object.Instantiate(m_HintTemplate.gameObject, m_Strip, false);
            clone.name = key;
            var rect = (RectTransform)clone.transform;
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(pivot.x, 0.5f);
            rect.anchoredPosition = position + new Vector2(0f, -m_Strip.sizeDelta.y * 0.5f + m_Strip.sizeDelta.y * 0.5f);
            var group = clone.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            var text = clone.GetComponent<TMP_Text>();
            text.alignment = pivot.x > 0.5f ? TextAlignmentOptions.MidlineRight : TextAlignmentOptions.MidlineLeft;
            if (clone.TryGetComponent(out EventSystemGlyphText glyphs))
                glyphs.Template = TextTables.Ui(key);
            if (clone.TryGetComponent(out PromptClick prompt)) {
                prompt.Configure(PromptClick.Target.Event);
                prompt.OnClick.RemoveAllListeners();
                prompt.OnClick.AddListener(() => { if (!Blocked && !RebindOpen) StepPage(direction); });
            }
            text.ForceMeshUpdate();
            rect.sizeDelta = new Vector2(text.preferredWidth, m_Strip.sizeDelta.y);
        }

        /// <summary>The panel's full-screen root (dialogs go on top of it).</summary>
        internal RectTransform Root => m_Root;

        /// <summary>
        /// A clickable glyph prompt like the hint bar's ("[A] Accept"), under <paramref name="parent"/>, sized to its
        /// text. Null if the menu has no hint template.
        /// </summary>
        internal RectTransform CreateHint(RectTransform parent, string key, Action onClick)
        {
            if (m_HintTemplate == null)
                return null;
            var rect = (RectTransform)AddHintClone(parent, key, onClick).transform;
            return rect;
        }

        private GameObject AddHintClone(RectTransform parent, string key, Action onClick)
        {
            var clone = UnityEngine.Object.Instantiate(m_HintTemplate.gameObject, parent, false);
            clone.name = key;
            var rect = (RectTransform)clone.transform;
            var group = clone.GetComponent<CanvasGroup>();
            group.alpha = 1f;
            group.interactable = true;
            group.blocksRaycasts = true;
            var text = clone.GetComponent<TMP_Text>();
            if (clone.TryGetComponent(out EventSystemGlyphText glyphs))
                glyphs.Template = TextTables.Ui(key);
            if (clone.TryGetComponent(out PromptClick prompt)) {
                prompt.Configure(PromptClick.Target.Event);
                prompt.OnClick.RemoveAllListeners();
                prompt.OnClick.AddListener(() => onClick());
            }
            text.ForceMeshUpdate();
            rect.sizeDelta = new Vector2(text.preferredWidth, rect.sizeDelta.y);
            return clone;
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

        private void BuildPrompt()
        {
            var j = m_Juice;
            m_Prompt = MainMenuController.CreateRect("Prompt", m_Root, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Prompt);
            m_PromptGroup = m_Prompt.gameObject.AddComponent<CanvasGroup>();
            // Dim tinted to the context: the darkest swatch, never grey. No framed card, just the title plate and buttons.
            MainMenuController.AddPlate(m_Prompt, Superficial35Palette.Black, j.creditsDimAlpha, null).raycastTarget = true;

            m_PromptPlate = MainMenuController.CreateRect("Heading Plate", m_Prompt, new Vector2(0.5f, 0.5f));
            MainMenuController.AddPlate(m_PromptPlate, Superficial35Palette.Primary, 1f, j.plateSprite);
            m_PromptHeading = MainMenuController.CreateText("Heading", m_PromptPlate, j.headingFont, 56f, Superficial35Palette.Black);
            MainMenuController.Stretch(m_PromptHeading.rectTransform);
            m_PromptPlate.anchoredPosition = new Vector2(0f, j.settingsConfirmButtonSize.y);

            (m_PromptLeft, m_PromptLeftLabel) = MakeButton(m_Prompt, "Left", () => OnPromptButton(true));
            (m_PromptRight, m_PromptRightLabel) = MakeButton(m_Prompt, "Right", () => OnPromptButton(false));
            float half = (j.settingsConfirmButtonSize.x + j.settingsRowSpacing) * 0.5f;
            m_PromptLeft.Rect.anchoredPosition = new Vector2(-half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_PromptRight.Rect.anchoredPosition = new Vector2(half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_PromptLeft.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = m_PromptRight };
            m_PromptRight.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = m_PromptLeft };
            m_Prompt.gameObject.SetActive(false);
        }

        private (MainMenuButton, TMP_Text) MakeButton(RectTransform parent, string name, Action onSubmit)
        {
            var j = m_Juice;
            var rect = MainMenuController.CreateRect(name, parent, new Vector2(0.5f, 0.5f));
            rect.sizeDelta = j.settingsConfirmButtonSize;
            var plate = MainMenuController.AddPlate(rect, j.idle.background, j.idlePlateAlpha, j.plateSprite);
            plate.raycastTarget = true;
            var label = MainMenuController.CreateText("Label", rect, j.headingFont, j.settingsLabelSize, j.idle.foreground);
            MainMenuController.Stretch(label.rectTransform, 24f);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            var button = rect.gameObject.AddComponent<MainMenuButton>();
            button.Init(j, plate, label, null);
            button.Submitted += _ => onSubmit();
            return (button, label);
        }
    }
}
