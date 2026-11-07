using System.Collections.Generic;
using System.Threading;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Menu.Transitions;
using CQC.Game.Playlists;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    public class GamemodePopulator : MonoBehaviour
    {
        [SerializeField] private GameModeDatabase db;
        [SerializeField] private GameObject buttonPrefab;
        [SerializeField] private Transform Transform;
        [SerializeField, Tooltip("Shows the highlighted mode. Optional.")] private GameModeDetailsPanel details;
        [SerializeField, Tooltip("Owns focus while open, so the list doesn't take it back. Optional.")] private GameModeRulesDialog rulesDialog;
        [SerializeField, Tooltip("Left/Right hint for the Solo / Teams switch; shown only while the highlighted mode has a team version. Optional.")]
        private GameObject variantHint;
        [SerializeField, Tooltip("Raised when an unlocked mode is submitted (gamepad South, Enter or click).")]
        private UnityEvent<GameModeDescription> onGameModeSubmitted = new();

        /// <summary>Raised with the chosen mode when the player submits an unlocked button.</summary>
        public event System.Action<GameModeDescription> GameModeSubmitted;
        /// <summary>Raised on UI Cancel while a mode button is selected.</summary>
        public event System.Action Cancelled;
        public UnityEvent<GameModeDescription> OnGameModeSubmitted => onGameModeSubmitted;

        private readonly List<GameModeDescription> m_SortedModes = new();
        private readonly List<GameModeSelectButton> m_Buttons = new();
        private CancellationTokenSource m_Cts;
        private GameModeSelectButton m_Focused;

        private void OnEnable()
        {
            // Team versions (e.g. Team Deathmatch) aren't listed: each button's Solo / Teams switch reaches them.
            GameModeUtil.GetListedModes(db, m_SortedModes);

            m_Cts = new CancellationTokenSource();
            _ = PopulateAsync(m_Cts.Token);
        }

        private void OnDisable()
        {
            m_Cts?.Cancel();
            m_Cts?.Dispose();
            m_Cts = null;

            foreach (var button in m_Buttons) {
                if (button != null)
                    Destroy(button.gameObject);
            }
            m_Buttons.Clear();
            m_Focused = null;
            if (variantHint != null)
                variantHint.SetActive(false);
        }

        // Keeps gamepad/keyboard working after a click on empty space clears the selection, and picks up input that
        // arrives before the list first selects.
        private void Update()
        {
            var es = EventSystem.current;
            if (m_Buttons.Count == 0 || SceneTransitioner.IsTransitioning || (rulesDialog != null && rulesDialog.IsOpen)
                || es == null || !es.isActiveAndEnabled || es.currentSelectedGameObject != null)
            {
                return;
            }

            if (m_Focused != null && m_Focused.gameObject.activeInHierarchy)
                es.SetSelectedGameObject(m_Focused.gameObject);
            else
                SelectFirstAvailable();
        }

        // One batched InstantiateAsync spreads the cost over frames; Result is in spawn order, so it matches the sorted modes.
        private async Awaitable PopulateAsync(CancellationToken token)
        {
            await Awaitable.MainThreadAsync();
            int count = m_SortedModes.Count;
            if (count == 0)
                return;

            var op = InstantiateAsync(buttonPrefab, count, Transform);
            await op;

            var instances = op.Result;
            if (token.IsCancellationRequested) {
                if (instances != null) {
                    foreach (var instance in instances)
                        Destroy(instance);
                }
                return;
            }

            await Awaitable.NextFrameAsync(token);

            for (int i = 0; i < instances.Length; i++) {
                var button = SetupButton(instances[i], m_SortedModes[i]);
                button.Focused += OnButtonFocused;
                button.Submitted += OnButtonSubmitted;
                button.Cancelled += OnButtonCancelled;
                button.VariantChanged += OnButtonVariantChanged;
                m_Buttons.Add(button);
            }

            // Async-spawned children don't dirty the parent's layout, so they keep a stale (off-screen) pose until rebuilt.
            if (Transform is RectTransform rect)
                LayoutRebuilder.ForceRebuildLayoutImmediate(rect);

            SelectFirstAvailable();
        }

        private void OnButtonFocused(GameModeSelectButton button)
        {
            m_Focused = button;
            if (variantHint != null)
                variantHint.SetActive(button.HasTeamVariant);
            if (details != null)
                details.Show(button.GameMode);
        }

        // Progression hook: the selected mode is button.GameMode.
        private void OnButtonSubmitted(GameModeSelectButton button)
        {
            var mode = button.GameMode;
            Debug.Log($"[GameModeSelect] Submitted '{mode.Name}'", mode);
            GameModeSubmitted?.Invoke(mode);
            onGameModeSubmitted.Invoke(mode);
        }

        private void OnButtonCancelled(GameModeSelectButton _) => Cancelled?.Invoke();

        // The switch picked the other version: it may be locked differently, and the details show that version.
        private void OnButtonVariantChanged(GameModeSelectButton button)
        {
            button.Locked = LockReason(button.GameMode) != null;
            if (button == m_Focused && details != null)
                details.Show(button.GameMode);
        }

        // Gamepad/keyboard navigation needs an initial selection; the sorted order puts available modes first.
        private void SelectFirstAvailable()
        {
            var es = EventSystem.current;
            if (es == null)
                return;

            foreach (var button in m_Buttons) {
                if (button != null && button.IsInteractable() && !button.Locked) {
                    es.SetSelectedGameObject(button.gameObject);
                    return;
                }
            }
        }

        /// <summary>
        /// Why <paramref name="mode"/> can't be picked: not in this build, or its player range shares no count with the
        /// active playlist (e.g. a 1-player mode in a 2-4 player playlist). Null when it can be picked.
        /// </summary>
        public static string LockReason(GameModeDescription mode)
        {
            if (mode == null)
                return string.Empty;
            if (!mode.IsAvailableInCurrentRelease)
                return mode.UnavailableReason;
            var playlist = GameStartupInfo.CurrentPlaylist;
            var modeRange = PlaylistRules.RangeOf(mode);
            if (playlist == null || playlist.IsEmpty || modeRange.Overlaps(playlist.PlayerRange))
                return null;
            return PlaylistRules.IncompatibleReason(modeRange, playlist.PlayerRange);
        }

        private static GameModeSelectButton SetupButton(GameObject instance, GameModeDescription mode)
        {
            var rect = (RectTransform)instance.transform;
            rect.anchoredPosition3D = Vector3.zero;
            rect.localRotation = Quaternion.identity;
            rect.localScale = Vector3.one;

            var button = instance.GetComponent<GameModeSelectButton>();
            button.ListedMode = mode;
            button.SetContent(mode.Name, mode.Icon);
            // Locked rather than non-interactable so gamepad navigation still reaches it and shows its details.
            button.Locked = LockReason(mode) != null;
            return button;
        }
    }
}
