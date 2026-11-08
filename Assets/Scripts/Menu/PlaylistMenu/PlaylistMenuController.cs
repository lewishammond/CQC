using System;
using System.Collections.Generic;
using System.Threading;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.Transitions;
using CQC.Game.Playlists;
using CQC.Game.Playlists.PlatformToolkit;
using CQC.Game.Playlists.Save;
using CQC.Game.UI.Palette;
using CQC.Game.UI.TextInput;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.PlaylistMenu
{
    /// <summary>
    /// Shows every entry in <see cref="GameStartupInfo.Playlist"/>. Submit (A) starts the playlist, Add More (X) goes
    /// back to Game Mode Select to add another, Save (Y) names the playlist and saves it through Platform Toolkit,
    /// Publish shares it on the Workshop (Steam builds) and Remove deletes the selected entry. Removing the only entry
    /// ends the playlist and returns to Game Mode Select (Main Menu for a playlist loaded from the Playlists browser).
    /// </summary>
    [AddComponentMenu("CQC/Menu/Playlist Menu Controller")]
    public sealed class PlaylistMenuController : MonoBehaviour
    {
        [Header("List")]
        [SerializeField, Tooltip("Row per entry; the themed game mode button.")] private GameModeSelectButton rowPrefab;
        [SerializeField] private RectTransform rowParent;
        [SerializeField, Tooltip("{0} is the 1-based position, {1} the mode, {2} the map. Edit the text in the UI string table.")] private LocalizedString rowFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString randomMapNameText = new();

        [Header("Header")]
        [SerializeField, Tooltip("Plate with the playlist's name, or the unsaved text.")] private TMP_Text playlistName;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString unsavedNameText = new();
        [SerializeField, Tooltip("Suggested when naming an unsaved playlist. Edit the text in the UI string table.")] private LocalizedString defaultNameText = new();
        [SerializeField, Tooltip("How many matches the playlist has.")] private TMP_Text matchCount;
        [SerializeField, Tooltip("Smart String; {0} is the number of matches. Edit the text in the UI string table.")]
        private LocalizedString matchCountLabelText = new();
        [SerializeField, Tooltip("{0} is the map, {1} the variant. Edit the text in the UI string table.")] private LocalizedString mapWithVariantFormatText = new();
        [SerializeField, Tooltip("Players every entry allows.")] private TMP_Text players;
        [SerializeField, Tooltip("{0} is the player range. Edit the text in the UI string table.")] private LocalizedString playersFormatText = new();
        [SerializeField, Tooltip("Selected entry's position, under the preview.")] private TMP_Text position;
        [SerializeField, Tooltip("{0} is the 1-based position, {1} the entry count. Edit the text in the UI string table.")] private LocalizedString positionFormatText = new();

        [Header("Selected Entry")]
        [SerializeField] private Image preview;
        [SerializeField, Tooltip("Shown for Random entries. Optional.")] private Sprite randomPreview;
        [SerializeField, Tooltip("Re-coloured with the selected entry's mode colour. Optional.")]
        private MenuBackgroundTint backgroundTint;
        [SerializeField] private Color randomThemeColor = Superficial35Palette.Cyan;

        [Header("Status")]
        [SerializeField, Tooltip("Save progress and results. Optional.")] private TMP_Text status;
        [SerializeField, Min(0f)] private float statusDuration = 3f;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString savingTextText = new();
        [SerializeField, Tooltip("{0} is the playlist name. Edit the text in the UI string table.")] private LocalizedString savedFormatText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString saveFailedTextText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString nameTitleText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString publishingText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString publishedText = new();
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString publishFailedText = new();
        [SerializeField, Min(1)] private int maxNameLength = 24;

        [Header("Flow")]
        [SerializeField, Tooltip("Player join; where Submit goes.")] private SceneTransitionTrigger start;
        [SerializeField, Tooltip("Game Mode Select; where Add More, and removing the last entry, go.")]
        private SceneTransitionTrigger gameModeSelect;
        [SerializeField, Tooltip("Map Select; where Cancel goes, taking back the entry added last.")]
        private SceneTransitionTrigger back;
        [SerializeField, Tooltip("Main Menu; where Cancel goes for a playlist loaded from the Playlists browser.")]
        private SceneTransitionTrigger mainMenu;

        [Header("Input")]
        [SerializeField, Tooltip("UI/AddMore")] private InputActionReference addMoreAction;
        [SerializeField, Tooltip("UI/Save")] private InputActionReference saveAction;
        [SerializeField, Tooltip("UI/Remove")] private InputActionReference removeAction;
        [SerializeField, Tooltip("UI/Publish: shares the playlist on the Workshop (Steam builds only).")]
        private InputActionReference publishAction;
        [SerializeField, Tooltip("Publish hint; hidden where there is no Workshop. Optional.")] private GameObject publishHint;

        [Header("Preview")]
        [SerializeField, Tooltip("Editor only: up to four of these fill the playlist when the scene is played with it empty.")]
        private GameModeDescription[] previewModes = Array.Empty<GameModeDescription>();

        private readonly List<GameModeSelectButton> m_Rows = new();
        private readonly List<TMP_Text> m_RowLabels = new();
        private readonly List<MapChoice> m_Choices = new();
        private IPlaylistStorage m_Storage;
        private Playlist m_Playlist;
        private CancellationTokenSource m_SaveCts;
        private float m_StatusHideTime;
        private bool m_Saving;
        private int m_SelectedIndex;

        // Falls back to finding UI/Publish next to Add More when the reference isn't wired.
        private InputAction PublishAction {
            get {
                if (publishAction != null && publishAction.action != null)
                    return publishAction.action;
                var asset = addMoreAction != null && addMoreAction.action != null ? addMoreAction.action.actionMap.asset : null;
                return asset != null ? asset.FindAction("UI/Publish") : null;
            }
        }

        private bool Busy => m_Saving || TextInputService.IsBusy || SceneTransitioner.IsTransitioning;

        private void Awake() => m_Storage = new PlatformToolkitPlaylistStorage();

        private void Start()
        {
            m_Playlist = GameStartupInfo.Playlist;
#if UNITY_EDITOR
            if (m_Playlist.IsEmpty)
                FillPreview(m_Playlist);
#endif
            m_Playlist.Changed += Rebuild;
            m_SelectedIndex = m_Playlist.Count - 1;
            Rebuild();
            SetStatus(null);
            if (publishHint != null)
                publishHint.SetActive(PlaylistWorkshop.Available != null);
        }

        private void OnEnable()
        {
            Bind(addMoreAction, OnAddMore);
            Bind(saveAction, OnSave);
            Bind(removeAction, OnRemove);
            Bind(PublishAction, OnPublish);
        }

        private void OnDisable()
        {
            Unbind(addMoreAction, OnAddMore);
            Unbind(saveAction, OnSave);
            Unbind(removeAction, OnRemove);
            Unbind(PublishAction, OnPublish);
        }

        private void OnDestroy()
        {
            if (m_Playlist != null)
                m_Playlist.Changed -= Rebuild;
            m_SaveCts?.Cancel();
            m_SaveCts?.Dispose();
        }

        private void Update()
        {
            if (status != null && status.gameObject.activeSelf && !m_Saving && Time.unscaledTime >= m_StatusHideTime)
                SetStatus(null);

            // Keeps gamepad/keyboard working after a click on empty space clears the selection.
            var es = EventSystem.current;
            if (!Busy && es != null && es.isActiveAndEnabled && es.currentSelectedGameObject == null)
                SelectRow(m_SelectedIndex);
        }

        private void Rebuild()
        {
            for (int i = m_Rows.Count; i < m_Playlist.Count; i++) {
                var row = Instantiate(rowPrefab, rowParent);
                row.Focused += OnRowFocused;
                row.Submitted += OnRowSubmitted;
                row.Cancelled += OnRowCancelled;
                m_Rows.Add(row);
            }
            for (int i = 0; i < m_Rows.Count; i++) {
                bool used = i < m_Playlist.Count;
                m_Rows[i].gameObject.SetActive(used);
                if (used)
                    SetRow(m_Rows[i], i, m_Playlist[i]);
            }
            if (rowParent != null)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rowParent);
            MatchRowTextSizes();

            if (playlistName != null)
                playlistName.text = string.IsNullOrWhiteSpace(m_Playlist.Name) ? unsavedNameText.Resolve() : m_Playlist.Name;
            if (matchCount != null)
                matchCount.text = matchCountLabelText.Resolve(m_Playlist.Count);
            if (players != null)
                players.text = playersFormatText.Resolve(m_Playlist.PlayerRange.ToDisplayString());

            m_SelectedIndex = Mathf.Clamp(m_SelectedIndex, 0, Mathf.Max(0, m_Playlist.Count - 1));
            SelectRow(m_SelectedIndex);
            ShowEntry(m_SelectedIndex);
        }

        private void SetRow(GameModeSelectButton row, int index, PlaylistEntry entry)
        {
            row.name = $"Entry {index + 1}";
            row.SetContent(rowFormatText.Resolve(index + 1, entry.Mode.Name, MapNameOf(entry)), entry.Mode.Icon);
            row.Locked = false;
        }

        private void SelectRow(int index)
        {
            var es = EventSystem.current;
            // m_Playlist is null after a script reload in Play Mode (it isn't serialized).
            if (es == null || m_Playlist == null || index < 0 || index >= m_Playlist.Count || index >= m_Rows.Count)
                return;
            es.SetSelectedGameObject(m_Rows[index].gameObject);
        }

        private void OnRowFocused(GameModeSelectButton row)
        {
            int index = m_Rows.IndexOf(row);
            if (index < 0 || index >= m_Playlist.Count)
                return;
            m_SelectedIndex = index;
            ShowEntry(index);
        }

        private void ShowEntry(int index)
        {
            bool has = index >= 0 && index < m_Playlist.Count;
            var entry = has ? m_Playlist[index] : null;

            if (preview != null) {
                var sprite = entry == null ? null : entry.IsRandomMap ? randomPreview : PreviewOf(entry);
                preview.sprite = sprite;
                preview.enabled = sprite != null;
            }
            if (position != null)
                position.text = entry != null ? positionFormatText.Resolve(index + 1, m_Playlist.Count) : string.Empty;
            if (backgroundTint != null && entry != null)
                backgroundTint.SetTheme(entry.IsRandomMap ? randomThemeColor : entry.Map.ThemeColor, true);
        }

        // Each label auto-sizes to fit, so longer rows would shrink on their own; all rows share the smallest size instead.
        private void MatchRowTextSizes()
        {
            m_RowLabels.Clear();
            for (int i = 0; i < m_Playlist.Count && i < m_Rows.Count; i++) {
                var label = m_Rows[i].GetComponentInChildren<TMP_Text>(true);
                if (label == null)
                    continue;
                label.enableAutoSizing = true;
                label.ForceMeshUpdate();
                m_RowLabels.Add(label);
            }
            float size = float.MaxValue;
            foreach (var label in m_RowLabels)
                size = Mathf.Min(size, label.fontSize);
            foreach (var label in m_RowLabels) {
                label.enableAutoSizing = false;
                label.fontSize = size;
            }
        }

        // The variant is only named when the mode lets the player choose between several of the map's variants.
        private string MapNameOf(PlaylistEntry entry)
        {
            if (entry.IsRandomMap)
                return randomMapNameText.Resolve();
            entry.Mode.GetMapChoices(m_Choices);
            var choice = m_Choices.Find(c => c.Map == entry.Map);
            bool namesVariant = choice != null && choice.Variants.Count > 1;
            m_Choices.Clear();
            return namesVariant
                ? mapWithVariantFormatText.Resolve(entry.Map.DisplayName, entry.Variant.VariantName)
                : entry.Map.DisplayName;
        }

        // Same rule as Map Select: the variant's own preview, else the chosen map's (maps can share variants).
        private static Sprite PreviewOf(PlaylistEntry entry)
        {
            if (entry.Variant.PreviewOverride != null)
                return entry.Variant.PreviewOverride;
            return entry.Map.Preview != null ? entry.Map.Preview : entry.Variant.Preview;
        }

        // Gamepad/keyboard Submit (A) starts; clicking a row only selects it.
        private void OnRowSubmitted(GameModeSelectButton row)
        {
            if (!row.PressedByPointer)
                StartPlaylist();
        }

        private void OnRowCancelled(GameModeSelectButton _) => Back();

        /// <summary>
        /// Back to Map Select, undoing the last add so the player can pick that match again. A playlist loaded from the
        /// Playlists browser goes back to the Main Menu instead and is dropped.
        /// </summary>
        public void Back()
        {
            if (Busy || m_Playlist.IsEmpty)
                return;
            if (GameStartupInfo.IsPlaylistLoaded && mainMenu != null) {
                if (mainMenu.TryTrigger())
                    GameStartupInfo.ClearPlaylist();
                return;
            }
            if (back == null)
                return;
            UndoLastAdd(m_Playlist);
            back.TryTrigger();
        }

        /// <summary>
        /// Removes the last entry and makes its mode and map the current choice, so Map Select opens where it was
        /// picked. Returns the removed entry, or null when the playlist is empty.
        /// </summary>
        public static PlaylistEntry UndoLastAdd(Playlist playlist)
        {
            if (playlist == null || playlist.IsEmpty)
                return null;
            var entry = playlist[playlist.Count - 1];
            playlist.RemoveLast();
            GameStartupInfo.SetGameMode(entry.Mode);
            GameStartupInfo.SetMap(entry.Variant);
            return entry;
        }

        /// <summary>Starts the playlist; Submit on a row, or the Start hint.</summary>
        public void StartPlaylist()
        {
            if (Busy || m_Playlist.IsEmpty || start == null)
                return;
            GameStartupInfo.PlaylistIndex = 0;
            start.TryTrigger();
        }

        private void OnAddMore(InputAction.CallbackContext _) => AddMore();

        /// <summary>Back to Game Mode Select to add another match.</summary>
        public void AddMore()
        {
            if (Busy || gameModeSelect == null)
                return;
            GameStartupInfo.SetGameMode(null);
            gameModeSelect.TryTrigger();
        }

        private void OnRemove(InputAction.CallbackContext _) => RemoveSelected();

        /// <summary>Removes the highlighted entry.</summary>
        public void RemoveSelected()
        {
            if (Busy)
                return;
            RemoveAt(m_SelectedIndex);
        }

        private void RemoveAt(int index)
        {
            if (index < 0 || index >= m_Playlist.Count)
                return;

            if (m_Playlist.Count == 1) {
                bool loaded = GameStartupInfo.IsPlaylistLoaded;
                GameStartupInfo.ClearPlaylist();
                GameStartupInfo.SetGameMode(null);
                GameStartupInfo.SetMap(null);
                var next = loaded && mainMenu != null ? mainMenu : gameModeSelect;
                if (next != null)
                    next.TryTrigger();
                return;
            }

            m_SelectedIndex = Mathf.Min(index, m_Playlist.Count - 2);
            m_Playlist.RemoveAt(index);
        }

        private void OnSave(InputAction.CallbackContext context) => Save();

        /// <summary>Names (when unsaved) and saves the playlist.</summary>
        public void Save()
        {
            if (Busy || m_Playlist.IsEmpty)
                return;
            _ = SaveAsync();
        }

        private async Awaitable SaveAsync()
        {
            m_Saving = true;
            m_SaveCts?.Dispose();
            m_SaveCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var token = m_SaveCts.Token;
            try {
                var initial = string.IsNullOrWhiteSpace(m_Playlist.Name) ? defaultNameText.Resolve() : m_Playlist.Name;
                var result = await TextInputService.RequestAsync(new TextInputRequest(nameTitleText.Resolve(), initial, maxNameLength), token);
                await Awaitable.MainThreadAsync();
                if (token.IsCancellationRequested || !result.Submitted || string.IsNullOrWhiteSpace(result.Text))
                    return;

                m_Playlist.Name = result.Text;
                Rebuild();
                SetStatus(savingTextText.Resolve(), false);
                await m_Storage.SaveAsync(m_Playlist, token);
                await Awaitable.MainThreadAsync();
                SetStatus(savedFormatText.Resolve(m_Playlist.Name));
            } catch (OperationCanceledException) {
            } catch (Exception e) {
                Debug.LogException(e, this);
                if (this != null)
                    SetStatus(saveFailedTextText.Resolve());
            } finally {
                m_Saving = false;
                if (this != null)
                    SelectRow(m_SelectedIndex);
            }
        }

        private void OnPublish(InputAction.CallbackContext _) => Publish();

        /// <summary>Shares the playlist on the Workshop, naming it first when unsaved. Does nothing without a Workshop.</summary>
        public void Publish()
        {
            var workshop = PlaylistWorkshop.Available;
            if (Busy || m_Playlist.IsEmpty || workshop == null)
                return;
            _ = PublishAsync(workshop);
        }

        private async Awaitable PublishAsync(IPlaylistWorkshop workshop)
        {
            m_Saving = true;
            m_SaveCts?.Dispose();
            m_SaveCts = CancellationTokenSource.CreateLinkedTokenSource(destroyCancellationToken);
            var token = m_SaveCts.Token;
            try {
                if (string.IsNullOrWhiteSpace(m_Playlist.Name)) {
                    var result = await TextInputService.RequestAsync(new TextInputRequest(nameTitleText.Resolve(), defaultNameText.Resolve(), maxNameLength), token);
                    await Awaitable.MainThreadAsync();
                    if (token.IsCancellationRequested || !result.Submitted || string.IsNullOrWhiteSpace(result.Text))
                        return;
                    m_Playlist.Name = result.Text;
                    Rebuild();
                }
                SetStatus(publishingText.Resolve(), false);
                await workshop.PublishAsync(m_Playlist, token);
                await Awaitable.MainThreadAsync();
                SetStatus(publishedText.Resolve());
            } catch (OperationCanceledException) {
            } catch (Exception e) {
                Debug.LogException(e, this);
                if (this != null)
                    SetStatus(publishFailedText.Resolve());
            } finally {
                m_Saving = false;
                if (this != null)
                    SelectRow(m_SelectedIndex);
            }
        }

        private void SetStatus(string text, bool autoHide = true)
        {
            if (status == null)
                return;
            status.gameObject.SetActive(!string.IsNullOrEmpty(text));
            status.text = text ?? string.Empty;
            m_StatusHideTime = autoHide ? Time.unscaledTime + statusDuration : float.MaxValue;
        }

#if UNITY_EDITOR
        private void FillPreview(Playlist playlist)
        {
            const int maxPreviewEntries = 4;
            foreach (var mode in previewModes) {
                if (playlist.Count >= maxPreviewEntries)
                    break;
                if (mode != null && playlist.CanAdd(mode, null))
                    playlist.Add(mode, null, null);
            }
        }
#endif

        // The UI module only enables its own actions, so these are enabled here.
        private static void Bind(InputActionReference reference, Action<InputAction.CallbackContext> callback)
            => Bind(reference != null ? reference.action : null, callback);

        private static void Unbind(InputActionReference reference, Action<InputAction.CallbackContext> callback)
            => Unbind(reference != null ? reference.action : null, callback);

        private static void Bind(InputAction action, Action<InputAction.CallbackContext> callback)
        {
            if (action == null)
                return;
            action.performed += callback;
            action.Enable();
        }

        private static void Unbind(InputAction action, Action<InputAction.CallbackContext> callback)
        {
            if (action == null)
                return;
            action.performed -= callback;
            action.Disable();
        }
    }
}
