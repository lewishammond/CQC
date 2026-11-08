using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using CQC.Game.Loading;
using CQC.Game.Localization;
using CQC.Game.Playlists;
using CQC.Game.Playlists.Save;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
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
    /// The main menu's Playlists screen: lists local saves and (Steam builds) subscribed Workshop playlists. Submit
    /// loads the focused one into <see cref="GameStartupInfo"/> and raises <see cref="PlaylistChosen"/>; Remove deletes a
    /// save or unsubscribes, after a confirm. Built in code from <see cref="MainMenuJuice"/>, like the settings screen.
    /// </summary>
    internal sealed class PlaylistBrowserPanel : IDisposable
    {
        private sealed class Row
        {
            public SavedPlaylistInfo Info;
            public IPlaylistLibrary Library;
            public MainMenuButton Button;
            public TMP_Text Label;
            public TMP_Text Tag;
        }

        private const string RemoveActionPath = "UI/Remove";
        private const string BrowseActionPath = "UI/Publish";

        private readonly MainMenuJuice m_Juice;
        private readonly CanvasGroup m_HintTemplate;
        private readonly IPlaylistStorage m_Storage;
        private readonly IPlaylistContentResolver m_Resolver;
        private readonly InputActionReference m_RemoveAction;
        private readonly object m_TweenId = new();
        private readonly List<Row> m_Rows = new();
        private readonly List<(RectTransform rect, CanvasGroup group)> m_Parts = new();
        private readonly List<string> m_Warnings = new();
        private readonly Dictionary<SavedPlaylistInfo, Playlist> m_Loaded = new();
        private readonly Dictionary<SavedPlaylistInfo, List<SkippedPlaylistEntry>> m_Skipped = new();
        private InputAction m_Remove;
        private InputAction m_Browse;

        private RectTransform m_Root;
        private TMP_Text m_Status;
        private RectTransform m_Viewport;
        private RectTransform m_Content;
        private TMP_Text m_Details;
        private RectTransform m_Hints;
        private RectTransform m_Prompt;
        private CanvasGroup m_PromptGroup;
        private RectTransform m_PromptPlate;
        private TMP_Text m_PromptHeading;
        private MainMenuButton m_PromptYes;
        private MainMenuButton m_PromptNo;
        private Row m_Focused;
        private CancellationTokenSource m_Cts;
        private int m_DetailsVersion;
        private bool m_Busy;

        public event Action Closed;
        /// <summary>Raised once a playlist is loaded into <see cref="GameStartupInfo.Playlist"/>.</summary>
        public event Action PlaylistChosen;

        public bool IsOpen { get; private set; }
        private bool PromptOpen => m_Prompt != null && m_Prompt.gameObject.activeSelf;

        public PlaylistBrowserPanel(MainMenuJuice juice, RectTransform canvas, CanvasGroup hintTemplate, IPlaylistStorage storage,
            IPlaylistContentResolver resolver, InputActionReference removeAction)
        {
            m_Juice = juice;
            m_HintTemplate = hintTemplate;
            m_Storage = storage;
            m_Resolver = resolver;
            m_RemoveAction = removeAction;
            Build(canvas);
        }

        public void Open()
        {
            if (IsOpen)
                return;
            IsOpen = true;
            m_Root.gameObject.SetActive(true);
            m_Root.SetAsLastSibling();
            HidePrompt(true);
            BindInput(true);

            DOTween.Kill(m_TweenId);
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
            _ = RefreshAsync();
        }

        /// <summary>Cancel: closes the confirm, or the screen.</summary>
        public void Back()
        {
            if (!IsOpen)
                return;
            if (PromptOpen) {
                HidePrompt(false);
                SelectFocused();
                return;
            }
            if (m_Busy)
                return;
            Close();
        }

        /// <summary>Keeps a selection alive for pads (call every frame while open).</summary>
        public void Tick()
        {
            if (!IsOpen)
                return;
            if (m_Remove != null && !m_Remove.enabled)
                m_Remove.Enable();
            if (m_Browse != null && !m_Browse.enabled)
                m_Browse.Enable();
            var es = EventSystem.current;
            if (es == null || es.currentSelectedGameObject != null)
                return;
            if (PromptOpen)
                Select(m_PromptNo);
            else
                SelectFocused();
        }

        public void Dispose()
        {
            BindInput(false);
            DOTween.Kill(m_TweenId);
            m_Cts?.Cancel();
            m_Cts?.Dispose();
            m_Cts = null;
        }

        private void Close()
        {
            IsOpen = false;
            BindInput(false);
            m_Cts?.Cancel();
            DOTween.Kill(m_TweenId);
            m_Root.gameObject.SetActive(false);
            Closed?.Invoke();
        }

        // ---------------------------------------------------------------- Listing

        private CancellationToken NewToken()
        {
            m_Cts?.Cancel();
            m_Cts?.Dispose();
            m_Cts = new CancellationTokenSource();
            return m_Cts.Token;
        }

        private async Awaitable RefreshAsync()
        {
            var token = NewToken();
            ClearRows();
            m_Loaded.Clear();
            m_Skipped.Clear();
            SetStatus(TextTables.Ui("Playlists.Loading"));
            SetDetails(string.Empty);

            await AddLibraryAsync(m_Storage, token);
            var workshop = PlaylistWorkshop.Available;
            if (workshop != null)
                await AddLibraryAsync(workshop, token);
            if (token.IsCancellationRequested)
                return;

            SetStatus(m_Rows.Count == 0 ? TextTables.Ui("Playlists.Empty") : string.Empty);
            LinkRows();
            LayoutRows();
            if (m_Rows.Count > 0)
                Select(m_Rows[0].Button);
            await MarkUnplayableAsync(token);
        }

        // Reads every row up front (cached for the details and Submit) and turns those with no playable match red.
        private async Awaitable MarkUnplayableAsync(CancellationToken token)
        {
            for (int i = 0; i < m_Rows.Count; i++) {
                var row = m_Rows[i];
                if (!row.Info.IsReady)
                    continue;
                var playlist = await LoadAsync(row, token);
                if (token.IsCancellationRequested || !IsOpen)
                    return;
                // Red only when the file was read and none of its matches survived; a failed read stays neutral
                // (choosing it reports the error) so a hiccup never marks a good playlist.
                bool unplayable = playlist != null && playlist.IsEmpty
                    && m_Skipped.TryGetValue(row.Info, out var skipped) && skipped.Count > 0;
                if (row.Button != null)
                    row.Button.Accent = unplayable ? Superficial35Palette.Danger : null;
            }
        }

        private async Awaitable AddLibraryAsync(IPlaylistLibrary library, CancellationToken token)
        {
            IReadOnlyList<SavedPlaylistInfo> infos;
            try {
                infos = await library.ListAsync(token);
                await Awaitable.MainThreadAsync();
            } catch (OperationCanceledException) {
                return;
            } catch (Exception e) {
                Debug.LogException(e);
                return;
            }
            if (token.IsCancellationRequested || !IsOpen)
                return;
            foreach (var info in infos)
                AddRow(info, library);
        }

        private void ClearRows()
        {
            foreach (var row in m_Rows)
                UnityEngine.Object.Destroy(row.Button.gameObject);
            m_Rows.Clear();
            m_Focused = null;
        }

        private void AddRow(SavedPlaylistInfo info, IPlaylistLibrary library)
        {
            var j = m_Juice;
            var rect = MainMenuController.CreateRect(info.Id, m_Content, new Vector2(0f, 1f), new Vector2(0.5f, 0.5f));
            rect.sizeDelta = j.settingsRowSize;
            var plate = MainMenuController.AddPlate(rect, j.idle.background, j.idlePlateAlpha, j.plateSprite);
            plate.raycastTarget = true;

            var label = MainMenuController.CreateText("Label", rect, j.headingFont, j.settingsLabelSize, j.idle.foreground);
            MainMenuController.Stretch(label.rectTransform, j.buttonTextInset);
            label.alignment = TextAlignmentOptions.MidlineLeft;
            label.enableAutoSizing = true;
            label.fontSizeMin = j.settingsLabelSize * 0.6f;
            label.fontSizeMax = j.settingsLabelSize;
            string name = info.IsReady
                ? (string.IsNullOrWhiteSpace(info.DisplayName) ? TextTables.Ui("Playlists.Untitled") : info.DisplayName)
                : TextTables.Ui("Playlists.Downloading");
            label.text = name.ToUpperForLocale();

            var tag = MainMenuController.CreateText("Tag", rect, j.bodyFont, j.buttonTagFontSize, j.disabled.foreground);
            MainMenuController.Stretch(tag.rectTransform, j.buttonTextInset);
            tag.alignment = TextAlignmentOptions.MidlineRight;
            string count = info.IsReady ? TextTables.Ui("Playlists.Matches", info.EntryCount) : string.Empty;
            tag.text = (info.Source == PlaylistSource.Workshop
                ? TextTables.Ui("Playlists.WorkshopTag", count)
                : count).ToUpperForLocale();
            label.margin = new Vector4(0f, 0f, tag.preferredWidth + 16f, 0f);

            var button = rect.gameObject.AddComponent<MainMenuButton>();
            button.interactable = info.IsReady;
            button.Init(j, plate, label, tag);
            var row = new Row { Info = info, Library = library, Button = button, Label = label, Tag = tag };
            button.Focused += _ => OnFocused(row);
            button.Submitted += b => _ = ChooseAsync(row);
            m_Rows.Add(row);
        }

        private void LinkRows()
        {
            for (int i = 0; i < m_Rows.Count; i++) {
                m_Rows[i].Button.navigation = new Navigation {
                    mode = Navigation.Mode.Explicit,
                    selectOnUp = FindInteractable(i, -1),
                    selectOnDown = FindInteractable(i, 1)
                };
            }
        }

        private Selectable FindInteractable(int from, int step)
        {
            for (int n = 1; n < m_Rows.Count; n++) {
                int i = ((from + step * n) % m_Rows.Count + m_Rows.Count) % m_Rows.Count;
                if (m_Rows[i].Button.IsInteractable())
                    return m_Rows[i].Button;
            }
            return null;
        }

        private void LayoutRows()
        {
            var j = m_Juice;
            float pitch = j.settingsRowSize.y + j.settingsRowSpacing;
            for (int i = 0; i < m_Rows.Count; i++)
                m_Rows[i].Button.Rect.anchoredPosition = new Vector2(j.settingsRowSize.x * 0.5f, -(i * pitch + j.settingsRowSize.y * 0.5f));
            m_Content.sizeDelta = new Vector2(j.settingsRowSize.x, Mathf.Max(0f, m_Rows.Count * pitch - j.settingsRowSpacing));
            m_Content.anchoredPosition = Vector2.zero;
        }

        // Scrolls the column so the focused row is inside the viewport.
        private void ScrollTo(Row row)
        {
            float pitch = m_Juice.settingsRowSize.y + m_Juice.settingsRowSpacing;
            int index = m_Rows.IndexOf(row);
            float top = index * pitch;
            float bottom = top + m_Juice.settingsRowSize.y;
            float offset = m_Content.anchoredPosition.y;
            float height = m_Viewport.rect.height;
            if (top < offset)
                offset = top;
            else if (bottom > offset + height)
                offset = bottom - height;
            DOTween.Kill(m_Content);
            m_Content.DOAnchorPosY(offset, m_Juice.partOut).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Content.gameObject);
        }

        // ---------------------------------------------------------------- Focus and details

        private void OnFocused(Row row)
        {
            m_Focused = row;
            ScrollTo(row);
            _ = ShowDetailsAsync(row);
        }

        private async Awaitable ShowDetailsAsync(Row row)
        {
            int version = ++m_DetailsVersion;
            SetDetails(string.Empty);
            var playlist = await LoadAsync(row, m_Cts != null ? m_Cts.Token : default);
            if (version != m_DetailsVersion || !IsOpen)
                return;
            if (playlist == null) {
                SetDetails(TextTables.Ui("Playlists.LoadFailed"));
                return;
            }
            var text = new StringBuilder();
            for (int i = 0; i < playlist.Count; i++) {
                var entry = playlist[i];
                string map = entry.IsRandomMap ? TextTables.Ui("Playlists.RandomMap") : entry.Map.DisplayName;
                text.AppendLine(TextTables.Ui("Playlists.EntryLine", i + 1, entry.Mode.Name, map));
            }
            if (m_Skipped.TryGetValue(row.Info, out var skipped) && skipped.Count > 0) {
                string danger = ColorUtility.ToHtmlStringRGB(Superficial35Palette.Danger);
                text.AppendLine().Append("<color=#").Append(danger).Append('>');
                text.AppendLine(TextTables.Ui("Playlists.Skipped", skipped.Count));
                foreach (var entry in skipped)
                    text.AppendLine(TextTables.Ui(ReasonKey(entry.Reason), entry.ModeName, entry.MapName));
                text.Append("</color>");
            }
            SetDetails(text.ToString());
        }

        /// <summary>The row's playlist, read and resolved once per refresh. Null when unreadable.</summary>
        private async Awaitable<Playlist> LoadAsync(Row row, CancellationToken token)
        {
            if (m_Loaded.TryGetValue(row.Info, out var cached))
                return cached;
            try {
                var bytes = await row.Library.ReadAsync(row.Info, token);
                await Awaitable.MainThreadAsync();
                m_Warnings.Clear();
                var skipped = new List<SkippedPlaylistEntry>();
                PlaylistSerializer.TryFromBytes(bytes, m_Resolver, out var playlist, m_Warnings, skipped);
                m_Skipped[row.Info] = skipped;
                foreach (var warning in m_Warnings)
                    Debug.LogWarning($"[Playlist] {row.Info.DisplayName}: {warning}");
                m_Loaded[row.Info] = playlist;
                return playlist;
            } catch (OperationCanceledException) {
                return null;
            } catch (Exception e) {
                Debug.LogException(e);
                return null;
            }
        }

        private static string ReasonKey(PlaylistSkipReason reason) => reason switch {
            PlaylistSkipReason.Missing => "Playlists.SkippedMissing",
            PlaylistSkipReason.PlayerCounts => "Playlists.SkippedPlayerCounts",
            _ => "Playlists.SkippedUnavailable"
        };

        // ---------------------------------------------------------------- Actions

        private async Awaitable ChooseAsync(Row row)
        {
            if (m_Busy || PromptOpen || !row.Info.IsReady)
                return;
            m_Busy = true;
            try {
                var playlist = await LoadAsync(row, m_Cts != null ? m_Cts.Token : default);
                if (!IsOpen)
                    return;
                if (playlist == null || playlist.IsEmpty) {
                    SetStatus(TextTables.Ui("Playlists.LoadFailed"), true);
                    return;
                }
                if (string.IsNullOrWhiteSpace(playlist.Name))
                    playlist.Name = row.Info.DisplayName;
                GameStartupInfo.LoadPlaylist(playlist);
                PlaylistChosen?.Invoke();
            } finally {
                m_Busy = false;
            }
        }

        private void OnBrowse(InputAction.CallbackContext _) => BrowseWorkshop();

        // Subscribing happens on the Workshop page; subscribed playlists join the list once downloaded (reopen to refresh).
        private void BrowseWorkshop()
        {
            if (!IsOpen || PromptOpen || m_Busy)
                return;
            var workshop = PlaylistWorkshop.Available;
            if (workshop == null || !workshop.OpenBrowser())
                SetStatus(TextTables.Ui("Playlists.WorkshopUnavailable"), true);
        }

        private void OnRemove(InputAction.CallbackContext _)
        {
            if (!IsOpen || m_Busy || PromptOpen || m_Focused == null)
                return;
            var row = m_Focused;
            string key = row.Info.Source == PlaylistSource.Workshop ? "Playlists.UnsubscribeConfirm" : "Playlists.DeleteConfirm";
            ShowPrompt(key, () => StartDelete(row));
        }

        private void StartDelete(Row row) => _ = DeleteAsync(row);

        private async Awaitable DeleteAsync(Row row)
        {
            m_Busy = true;
            try {
                await row.Library.DeleteAsync(row.Info, m_Cts != null ? m_Cts.Token : default);
                await Awaitable.MainThreadAsync();
            } catch (OperationCanceledException) {
                return;
            } catch (Exception e) {
                Debug.LogException(e);
                SetStatus(TextTables.Ui("Playlists.DeleteFailed"), true);
                return;
            } finally {
                m_Busy = false;
            }
            if (!IsOpen)
                return;
            int index = m_Rows.IndexOf(row);
            m_Rows.Remove(row);
            m_Loaded.Remove(row.Info);
            m_Skipped.Remove(row.Info);
            UnityEngine.Object.Destroy(row.Button.gameObject);
            LinkRows();
            LayoutRows();
            if (m_Rows.Count == 0) {
                m_Focused = null;
                SetDetails(string.Empty);
                SetStatus(TextTables.Ui("Playlists.Empty"));
                return;
            }
            Select(m_Rows[Mathf.Clamp(index, 0, m_Rows.Count - 1)].Button);
        }

        // The UI module plays from its own copy of the actions asset, so the action is looked up there (like Settings);
        // the project asset's reference only names it.
        private void BindInput(bool on)
        {
            if (m_Remove != null)
                m_Remove.performed -= OnRemove;
            if (m_Browse != null)
                m_Browse.performed -= OnBrowse;
            m_Browse = null;
            if (!on)
                return;
            var es = EventSystem.current;
            var module = es != null ? es.GetComponent<InputSystemUIInputModule>() : null;
            if (PlaylistWorkshop.Current != null && module != null && module.actionsAsset != null) {
                m_Browse = module.actionsAsset.FindAction(BrowseActionPath);
                if (m_Browse != null) {
                    m_Browse.performed += OnBrowse;
                    m_Browse.Enable();
                }
            }
            var reference = m_RemoveAction != null ? m_RemoveAction.action : null;
            string path = reference != null ? $"{reference.actionMap.name}/{reference.name}" : RemoveActionPath;
            m_Remove = module != null && module.actionsAsset != null ? module.actionsAsset.FindAction(path) : reference;
            if (m_Remove == null)
                Debug.LogWarning($"[Playlist] No '{path}' action; Delete is unavailable.");
            if (m_Remove == null)
                return;
            m_Remove.performed += OnRemove;
            m_Remove.Enable();
        }

        private void SelectFocused()
        {
            if (m_Focused != null && m_Rows.Contains(m_Focused))
                Select(m_Focused.Button);
            else if (m_Rows.Count > 0)
                Select(m_Rows[0].Button);
        }

        private static void Select(Selectable target)
        {
            var es = EventSystem.current;
            if (es != null && target != null && target.IsInteractable())
                es.SetSelectedGameObject(target.gameObject);
        }

        private void SetStatus(string text, bool error = false)
        {
            m_Status.text = (text ?? string.Empty).ToUpperForLocale();
            m_Status.color = error ? Superficial35Palette.Danger : Superficial35Palette.Text;
        }

        private void SetDetails(string text) => m_Details.text = text ?? string.Empty;

        // ---------------------------------------------------------------- Confirm

        private Action m_OnConfirm;

        private void ShowPrompt(string headingKey, Action onConfirm)
        {
            m_OnConfirm = onConfirm;
            string text = TextTables.Ui(headingKey).ToUpperForLocale();
            m_PromptHeading.text = text;
            m_PromptPlate.sizeDelta = new Vector2(m_PromptHeading.GetPreferredValues(text, 2000f, 200f).x, 56f) + new Vector2(32f, 12f) * 2f;
            m_Prompt.gameObject.SetActive(true);
            m_Prompt.SetAsLastSibling();
            DOTween.Kill(m_PromptGroup);
            m_PromptGroup.alpha = 0f;
            m_PromptGroup.DOFade(1f, m_Juice.partIn).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(m_Prompt.gameObject);
            Select(m_PromptNo); // The safe choice has focus.
        }

        private void HidePrompt(bool instant)
        {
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

        private void OnPromptButton(bool confirm)
        {
            var action = m_OnConfirm;
            m_OnConfirm = null;
            HidePrompt(false);
            if (confirm)
                action?.Invoke();
            else
                SelectFocused();
        }

        // ---------------------------------------------------------------- Building

        private void Build(RectTransform canvas)
        {
            var j = m_Juice;
            var topLeft = new Vector2(0f, 1f);
            m_Root = MainMenuController.CreateRect("Playlists", canvas, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Root);
            m_Root.gameObject.AddComponent<CanvasGroup>();

            // Title: the Cyan plate in the game title's place, like Settings.
            string title = TextTables.Ui("Playlists.Title").ToUpperForLocale();
            var plate = MainMenuController.CreateRect("Title Plate", m_Root, topLeft);
            MainMenuController.AddPlate(plate, Superficial35Palette.Primary, 1f, j.plateSprite);
            var titleText = MainMenuController.CreateText("Title", plate, j.headingFont, j.titleFontSize, Superficial35Palette.Black);
            MainMenuController.Stretch(titleText.rectTransform);
            titleText.text = title;
            var titleSize = titleText.GetPreferredValues(title, 4000f, 400f);
            plate.sizeDelta = new Vector2(titleSize.x, j.titleFontSize) + j.titlePadding * 2f;
            plate.anchoredPosition = j.settingsTitleOffset;
            AddPart(plate);

            m_Status = MainMenuController.CreateText("Status", m_Root, j.headingFont, j.subtitleFontSize, Superficial35Palette.Text);
            var status = m_Status.rectTransform;
            MainMenuController.SetAnchors(status, topLeft);
            status.pivot = new Vector2(0f, 0.5f);
            status.sizeDelta = new Vector2(j.settingsRowSize.x, j.subtitleFontSize + 8f);
            status.anchoredPosition = j.settingsTitleOffset + new Vector2(j.titlePadding.x * 0.5f, -plate.sizeDelta.y - 14f - (j.subtitleFontSize + 8f) * 0.5f);
            m_Status.alignment = TextAlignmentOptions.MidlineLeft;
            AddPart(status);

            // The list sits in the menu column, clipped above the hint bar.
            m_Viewport = MainMenuController.CreateRect("Viewport", m_Root, topLeft);
            m_Viewport.pivot = topLeft;
            m_Viewport.anchoredPosition = new Vector2(j.columnOffset.x, j.settingsTitleOffset.y - j.settingsTabsTop);
            m_Viewport.sizeDelta = new Vector2(j.settingsRowSize.x, j.playlistsListHeight);
            m_Viewport.gameObject.AddComponent<RectMask2D>();
            m_Content = MainMenuController.CreateRect("Rows", m_Viewport, topLeft);
            m_Content.pivot = topLeft;
            AddPart(m_Viewport);

            // The focused playlist's matches, in the empty space right of the list.
            m_Details = MainMenuController.CreateText("Details", m_Root, j.bodyFont, j.settingsDescriptionSize, Superficial35Palette.Text);
            var details = m_Details.rectTransform;
            MainMenuController.SetAnchors(details, topLeft);
            details.pivot = topLeft;
            details.anchoredPosition = m_Viewport.anchoredPosition + new Vector2(j.settingsRowSize.x + j.settingsSideGap, 0f);
            details.sizeDelta = new Vector2(j.settingsSideWidth, j.playlistsListHeight);
            m_Details.alignment = TextAlignmentOptions.TopLeft;
            m_Details.textWrappingMode = TextWrappingModes.Normal;
            AddPart(details);

            BuildHints();
            BuildPrompt();
            m_Root.gameObject.SetActive(false);
        }

        private void AddPart(RectTransform rect)
        {
            var group = rect.GetComponent<CanvasGroup>();
            if (group == null)
                group = rect.gameObject.AddComponent<CanvasGroup>();
            m_Parts.Add((rect, group));
        }

        // Hint bar in the Back hint's place: [A] Play, [View] Delete, (Steam) Browse Workshop, [B] Back.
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
            x = AddHint("Playlists.HintPlay", x, () => { if (m_Focused != null) _ = ChooseAsync(m_Focused); });
            x = AddHint("Playlists.HintDelete", x, () => OnRemove(default));
            if (PlaylistWorkshop.Current != null)
                x = AddHint("Playlists.HintBrowse", x, BrowseWorkshop);
            AddHint("Playlists.HintBack", x, Back);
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
            if (clone.TryGetComponent(out EventSystemGlyphText glyphs))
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

        // Confirm: a dim, the question in a Cyan title plate, and two buttons. No framed card.
        private void BuildPrompt()
        {
            var j = m_Juice;
            m_Prompt = MainMenuController.CreateRect("Confirm", m_Root, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(m_Prompt);
            m_PromptGroup = m_Prompt.gameObject.AddComponent<CanvasGroup>();
            MainMenuController.AddPlate(m_Prompt, Superficial35Palette.Black, j.creditsDimAlpha, null).raycastTarget = true;

            m_PromptPlate = MainMenuController.CreateRect("Heading Plate", m_Prompt, new Vector2(0.5f, 0.5f));
            MainMenuController.AddPlate(m_PromptPlate, Superficial35Palette.Primary, 1f, j.plateSprite);
            m_PromptHeading = MainMenuController.CreateText("Heading", m_PromptPlate, j.headingFont, 56f, Superficial35Palette.Black);
            MainMenuController.Stretch(m_PromptHeading.rectTransform);
            m_PromptPlate.anchoredPosition = new Vector2(0f, j.settingsConfirmButtonSize.y);

            m_PromptYes = MakeButton(m_Prompt, "Playlists.Delete", () => OnPromptButton(true));
            m_PromptNo = MakeButton(m_Prompt, "Playlists.Keep", () => OnPromptButton(false));
            float half = (j.settingsConfirmButtonSize.x + j.settingsRowSpacing) * 0.5f;
            m_PromptYes.Rect.anchoredPosition = new Vector2(-half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_PromptNo.Rect.anchoredPosition = new Vector2(half, -j.settingsConfirmButtonSize.y * 0.5f);
            m_PromptYes.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnRight = m_PromptNo };
            m_PromptNo.navigation = new Navigation { mode = Navigation.Mode.Explicit, selectOnLeft = m_PromptYes };
            m_Prompt.gameObject.SetActive(false);
        }

        private MainMenuButton MakeButton(RectTransform parent, string labelKey, Action onSubmit)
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
            button.Submitted += _ => onSubmit();
            return button;
        }
    }
}
