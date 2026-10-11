using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Maps;
using CQC.Game.Menu.Transitions;
using CQC.Game.Playlists;
using CQC.Game.Release;
using TMPro;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Offers the maps allowed by the chosen game mode, plus a Random entry first when there is more than one.
    /// Submitting adds the mode and variant (or Random, rolled when the match starts) to <see cref="GameStartupInfo.Playlist"/>
    /// before moving on; Cancel clears the map and goes back. Maps sharing no player count with the playlist show locked.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Select Controller")]
    public sealed class MapSelectController : MonoBehaviour
    {
        [Header("Parts")]
        [SerializeField, Tooltip("The focus target; sits on the name plate.")] private MapCarousel carousel;
        [SerializeField] private MapBackdrop backdrop;
        [SerializeField] private MapStrip strip;
        [SerializeField, Tooltip("Strip counter. {0} is the shown entry, {1} the total. Edit the text in the UI string table.")]
        private LocalizedString counterFormatText = new();
        [SerializeField] private MapDetailsPanel details;
        [SerializeField, Tooltip("Header showing the chosen game mode's name.")] private TMP_Text modeName;
        [SerializeField, Tooltip("{0} is the game mode's name. Edit the text in the UI string table.")] private LocalizedString modeNameFormatText = new();
        [SerializeField, Tooltip("Menu background re-coloured with the shown map's theme colour. Optional.")]
        private GameModeSelect.MenuBackgroundTint backgroundTint;
        [SerializeField, Tooltip("Background colour while Random is selected.")]
        private Color randomThemeColor = Superficial35Palette.Cyan;
        [SerializeField, Tooltip("Shown instead of the strip when the mode allows no maps.")]
        private GameObject emptyState;

        [Header("Random")]
        [SerializeField, Tooltip("Offer a Random entry first in the strip when the mode allows two or more maps.")]
        private bool offerRandom = true;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString randomThumbnailNameText = new();
        [SerializeField, Tooltip("Backdrop shown while Random is selected. Optional; empty shows what is behind.")]
        private Sprite randomPreview;

        [Header("Locked")]
        [SerializeField, Tooltip("Cover shown over the preview while the shown map isn't in this build. Optional.")]
        private GameObject lockedOverlay;
        [SerializeField] private TMP_Text lockedMessage;
        [SerializeField, Tooltip("Shown on maps that are in the Full Game but not this build. Edit the text in the UI string table.")] private LocalizedString lockedTextText = new();
        [SerializeField, Tooltip("Shown on Demo-only maps outside the Demo. Edit the text in the UI string table.")] private LocalizedString demoOnlyTextText = new();
        [SerializeField, Tooltip("Shown on maps that aren't in any release yet. Edit the text in the UI string table.")] private LocalizedString unreleasedTextText = new();
        [SerializeField, Tooltip("\"Select\" hint; hidden while the shown map can't be played.")]
        private GameObject selectPrompt;

        [Header("Flow")]
        [SerializeField, Tooltip("Where to go once a map is chosen.")] private SceneTransitionTrigger next;
        [SerializeField, Tooltip("Where Cancel goes.")] private SceneTransitionTrigger back;

        [Header("Input")]
        [SerializeField, Tooltip("UI/Previous: steps to the previous map.")] private InputActionReference previousMap;
        [SerializeField, Tooltip("UI/Next: steps to the next map.")] private InputActionReference nextMap;
        [SerializeField, Tooltip("UI/PreviousTab: cycles to the previous variant.")] private InputActionReference previousVariant;
        [SerializeField, Tooltip("UI/NextTab: cycles to the next variant.")] private InputActionReference nextVariant;

        [Header("Preview")]
        [SerializeField, Tooltip("Editor/dev builds only: used when the scene is played without a mode chosen, e.g. opened directly.")]
        private GameModeDescription previewMode;

        private readonly List<MapChoice> m_Choices = new();
        private readonly List<int> m_VariantIndices = new();
        private GameModeDescription m_Mode;
        private PlayerRange m_PlaylistRange = PlayerRange.Any;
        // Entry index: 0 is Random when offered, the rest map onto m_Choices.
        private int m_Index;
        private bool m_HasRandom;

        private int EntryCount => m_Choices.Count + (m_HasRandom ? 1 : 0);
        private int ChoiceIndex(int entry) => entry - (m_HasRandom ? 1 : 0);
        private bool IsRandom(int entry) => m_HasRandom && entry == 0;
        private MapChoice Current => !IsRandom(m_Index) && m_Choices.Count > 0 ? m_Choices[ChoiceIndex(m_Index)] : null;
        private bool IsLocked(MapChoice choice) => choice != null && !IsPickable(choice.Map);
        // Unlocked in this build and shares a player count with the playlist under this mode.
        private bool IsPickable(Map map)
            => map != null && map.IsAvailableInCurrentRelease && PlaylistRules.Fits(m_Mode, map, m_PlaylistRange);

        // In Start so the parts have run Awake before the first Refresh.
        private void Start()
        {
            var mode = GameStartupInfo.GameMode as GameModeDescription;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (mode == null && previewMode != null)
                mode = previewMode;
#endif
            m_Mode = mode;
            var playlist = GameStartupInfo.CurrentPlaylist;
            m_PlaylistRange = playlist != null ? playlist.PlayerRange : PlayerRange.Any;
            m_Choices.Clear();
            mode?.GetMapChoices(m_Choices);
            if (mode == null)
                Debug.LogWarning("[MapSelect] No game mode chosen and no preview mode set.", this);
            else if (m_Choices.Count == 0)
                Debug.LogWarning($"[MapSelect] '{mode.Name}' allows no maps.", this);

            if (modeName != null)
                modeName.text = mode != null ? modeNameFormatText.Resolve(mode.Name) : string.Empty;

            m_VariantIndices.Clear();
            for (int i = 0; i < m_Choices.Count; i++)
                m_VariantIndices.Add(0);
            // Random only lands on maps unlocked in this build, so it needs two of those to be worth offering.
            m_HasRandom = offerRandom && RandomMapPicker.CountPickable(m_Choices, IsPickable) > 1;
            m_Index = m_HasRandom ? 1 : 0;
            RestorePreviousChoice();

            bool hasMaps = m_Choices.Count > 0;
            if (emptyState != null)
                emptyState.SetActive(!hasMaps);
            if (carousel != null)
                carousel.interactable = hasMaps;
            if (strip != null) {
                strip.gameObject.SetActive(hasMaps);
                BuildStrip();
            }
            if (!hasMaps) {
                if (lockedOverlay != null)
                    lockedOverlay.SetActive(false);
                if (details != null)
                    details.Clear();
                if (backdrop != null)
                    backdrop.Show(null, 0, false);
                return;
            }
            Refresh(0, false);
        }

        private void OnEnable()
        {
            if (carousel != null) {
                carousel.Stepped += Step;
                carousel.Submitted += Submit;
                carousel.Cancelled += Cancel;
            }
            if (strip != null)
                strip.Clicked += Jump;
            if (details != null)
                details.VariantClicked += SelectVariant;
            Bind(previousMap, OnPreviousMap);
            Bind(nextMap, OnNextMap);
            Bind(previousVariant, OnPreviousVariant);
            Bind(nextVariant, OnNextVariant);
        }

        private void OnDisable()
        {
            if (carousel != null) {
                carousel.Stepped -= Step;
                carousel.Submitted -= Submit;
                carousel.Cancelled -= Cancel;
            }
            if (strip != null)
                strip.Clicked -= Jump;
            if (details != null)
                details.VariantClicked -= SelectVariant;
            Unbind(previousMap, OnPreviousMap);
            Unbind(nextMap, OnNextMap);
            Unbind(previousVariant, OnPreviousVariant);
            Unbind(nextVariant, OnNextVariant);
        }

        // Keeps gamepad/keyboard working after a click on empty space or a thumbnail clears the selection.
        private void Update()
        {
            var es = EventSystem.current;
            if (es != null && es.isActiveAndEnabled && es.currentSelectedGameObject == null && carousel != null)
                es.SetSelectedGameObject(carousel.gameObject);
        }

        private void Step(int direction)
        {
            if (EntryCount < 2 || SceneTransitioner.IsTransitioning)
                return;
            m_Index = CarouselIndex.Wrap(m_Index + direction, EntryCount);
            Refresh(direction, true);
        }

        // A click on another thumbnail shows it; a click on the shown one picks it.
        private void Jump(int entry)
        {
            if (SceneTransitioner.IsTransitioning || entry < 0 || entry >= EntryCount)
                return;
            if (entry == m_Index) {
                Submit();
                return;
            }
            int direction = entry > m_Index ? 1 : -1;
            m_Index = entry;
            Refresh(direction, true);
        }

        private void OnPreviousMap(InputAction.CallbackContext _) => StepCarousel(-1);
        private void OnNextMap(InputAction.CallbackContext _) => StepCarousel(1);
        private void OnPreviousVariant(InputAction.CallbackContext _) => CycleVariant(-1);
        private void OnNextVariant(InputAction.CallbackContext _) => CycleVariant(1);

        // Through the carousel so stepping only happens while it is the focused, interactable target.
        private void StepCarousel(int direction)
        {
            if (carousel != null && EventSystem.current != null
                && EventSystem.current.currentSelectedGameObject == carousel.gameObject)
                carousel.Step(direction);
        }

        private void CycleVariant(int direction)
        {
            var choice = Current;
            if (choice == null || choice.Variants.Count < 2)
                return;
            int choiceIndex = ChoiceIndex(m_Index);
            SelectVariant(CarouselIndex.Wrap(m_VariantIndices[choiceIndex] + direction, choice.Variants.Count));
        }

        private void SelectVariant(int variantIndex)
        {
            var choice = Current;
            if (choice == null || SceneTransitioner.IsTransitioning)
                return;
            int choiceIndex = ChoiceIndex(m_Index);
            if (variantIndex == m_VariantIndices[choiceIndex] || variantIndex < 0 || variantIndex >= choice.Variants.Count)
                return;

            m_VariantIndices[choiceIndex] = variantIndex;
            var preview = PreviewOf(choice, variantIndex);
            if (details != null)
                details.SetVariant(variantIndex);
            if (backdrop != null)
                backdrop.Show(preview, 0, true);
            if (strip != null)
                strip.SetPreview(m_Index, preview);
        }

        private void Submit()
        {
            if (m_Choices.Count == 0 || m_Mode == null || SceneTransitioner.IsTransitioning)
                return;

            // Random stays random in the playlist: the map is rolled once the player count is known.
            MapVariant variant = null;
            if (!IsRandom(m_Index)) {
                int choiceIndex = ChoiceIndex(m_Index);
                if (IsLocked(m_Choices[choiceIndex]))
                    return;
                variant = m_Choices[choiceIndex].Variants[m_VariantIndices[choiceIndex]];
            }

            var playlist = GameStartupInfo.Playlist;
            // The shown map, not variant.Map: maps can share variant assets.
            var map = variant != null ? Current.Map : null;
            if (!playlist.CanAdd(m_Mode, map)) {
                Debug.LogWarning($"[MapSelect] '{m_Mode.Name}' on '{(map != null ? map.DisplayName : "Random")}' doesn't fit the playlist's {playlist.PlayerRange} players.", this);
                return;
            }
            playlist.Add(m_Mode, map, variant);
            Debug.Log(map != null
                ? $"[MapSelect] Added '{m_Mode.Name}' on '{map.DisplayName}' ({variant.VariantName}) to the playlist ({playlist.Count})"
                : $"[MapSelect] Added '{m_Mode.Name}' on Random to the playlist ({playlist.Count})", this);

            // Remembered so coming back here (to add another) starts on the same map.
            if (variant != null)
                GameStartupInfo.SetMap(variant);
            if (next != null)
                next.TryTrigger();
        }

        private void Cancel()
        {
            if (SceneTransitioner.IsTransitioning || back == null)
                return;
            GameStartupInfo.SetMap(null);
            back.TryTrigger();
        }

        private void BuildStrip()
        {
            strip.SetCount(EntryCount);
            for (int entry = 0; entry < EntryCount; entry++) {
                if (IsRandom(entry)) {
                    strip.SetEntry(entry, null, randomThumbnailNameText.Resolve(), true);
                    continue;
                }
                int choiceIndex = ChoiceIndex(entry);
                var choice = m_Choices[choiceIndex];
                strip.SetEntry(entry, PreviewOf(choice, m_VariantIndices[choiceIndex]), choice.Map.DisplayName, false, IsLocked(choice));
            }
        }

        private void Refresh(int direction, bool animate)
        {
            if (m_Choices.Count == 0)
                return;

            if (IsRandom(m_Index)) {
                if (backdrop != null) {
                    backdrop.Show(randomPreview, direction, animate);
                    backdrop.ShowVideo(null);
                }
                if (backgroundTint != null)
                    backgroundTint.SetTheme(randomThemeColor, animate);
                if (details != null)
                    details.ShowRandom(RandomMapPicker.CountPickable(m_Choices, IsPickable), animate);
                if (strip != null)
                    strip.SetCounter(string.Empty);
            } else {
                int choiceIndex = ChoiceIndex(m_Index);
                var choice = m_Choices[choiceIndex];
                int variantIndex = m_VariantIndices[choiceIndex];
                if (backdrop != null) {
                    backdrop.Show(PreviewOf(choice, variantIndex), direction, animate);
                    backdrop.ShowVideo(choice.Map.PreviewVideo);
                }
                if (backgroundTint != null)
                    backgroundTint.SetTheme(choice.Map.ThemeColor, animate);
                if (details != null)
                    details.Show(choice, variantIndex, animate);
                if (strip != null)
                    strip.SetCounter(counterFormatText.Resolve(choiceIndex + 1, m_Choices.Count));
            }

            bool locked = IsLocked(Current);
            if (lockedOverlay != null)
                lockedOverlay.SetActive(locked);
            if (locked && lockedMessage != null)
                lockedMessage.text = LockedTextFor(Current.Map);
            if (selectPrompt != null)
                selectPrompt.SetActive(!locked);

            if (strip != null)
                strip.Select(m_Index, animate);
        }

        private string LockedTextFor(Map map)
        {
            if (map.IsAvailableInCurrentRelease)
                return PlaylistRules.IncompatibleReason(PlaylistRules.RangeOf(m_Mode).Intersect(PlaylistRules.RangeOf(map)),
                    m_PlaylistRange);
            if ((map.InRelease & ReleaseFlags.FullGame) != 0)
                return lockedTextText.Resolve();
            return (map.InRelease & ReleaseFlags.Demo) != 0
                ? demoOnlyTextText.Resolve()
                : unreleasedTextText.Resolve();
        }

        // Falls back to the shown map's preview rather than the variant's own map, since maps can share variants.
        private static Sprite PreviewOf(MapChoice choice, int variantIndex)
        {
            var variant = choice.Variants[variantIndex];
            if (variant.PreviewOverride != null)
                return variant.PreviewOverride;
            return choice.Map.Preview != null ? choice.Map.Preview : variant.Preview;
        }

        // Coming back to this screen starts on the map that was picked last time, if the mode still allows it.
        private void RestorePreviousChoice()
        {
            if (GameStartupInfo.Map is not MapVariant chosen)
                return;
            for (int i = 0; i < m_Choices.Count; i++) {
                int variantIndex = m_Choices[i].Variants.IndexOf(chosen);
                if (variantIndex < 0)
                    continue;
                m_Index = i + (m_HasRandom ? 1 : 0);
                m_VariantIndices[i] = variantIndex;
                return;
            }
        }

        // The UI module only enables its own actions, so these are enabled here.
        private static void Bind(InputActionReference reference, System.Action<InputAction.CallbackContext> callback)
        {
            var action = reference != null ? reference.action : null;
            if (action == null)
                return;
            action.performed += callback;
            action.Enable();
        }

        private static void Unbind(InputActionReference reference, System.Action<InputAction.CallbackContext> callback)
        {
            var action = reference != null ? reference.action : null;
            if (action == null)
                return;
            action.performed -= callback;
            action.Disable();
        }

#if UNITY_EDITOR
        private void Reset()
        {
            carousel = GetComponentInChildren<MapCarousel>(true);
            backdrop = GetComponentInChildren<MapBackdrop>(true);
            strip = GetComponentInChildren<MapStrip>(true);
            details = GetComponentInChildren<MapDetailsPanel>(true);
        }
#endif
    }
}
