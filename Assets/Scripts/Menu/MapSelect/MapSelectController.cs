using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Loading;
using CQC.Game.Maps;
using CQC.Game.Menu.Transitions;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Offers the maps allowed by the chosen game mode. The submitted variant is stored with
    /// <see cref="GameStartupInfo.SetMap"/> before moving on; Cancel clears it and goes back.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Select Controller")]
    public sealed class MapSelectController : MonoBehaviour
    {
        [Header("Parts")]
        [SerializeField] private MapCarousel carousel;
        [SerializeField] private MapCarouselView view;
        [SerializeField] private MapDetailsPanel details;
        [SerializeField, Tooltip("Shows the chosen game mode's name.")] private TMP_Text modeName;
        [SerializeField, Tooltip("Shown instead of the carousel when the mode allows no maps.")]
        private GameObject emptyState;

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
        private int m_Index;

        private MapChoice Current => m_Choices.Count > 0 ? m_Choices[m_Index] : null;

        // In Start so the view and details panel have run Awake before the first Refresh.
        private void Start()
        {
            var mode = GameStartupInfo.GameMode;
#if UNITY_EDITOR || DEVELOPMENT_BUILD
            if (mode == null && previewMode != null)
                mode = previewMode;
#endif
            m_Choices.Clear();
            mode?.GetMapChoices(m_Choices);
            if (mode == null)
                Debug.LogWarning("[MapSelect] No game mode chosen and no preview mode set.", this);
            else if (m_Choices.Count == 0)
                Debug.LogWarning($"[MapSelect] '{mode.Name}' allows no maps.", this);

            if (modeName != null)
                modeName.text = mode != null ? mode.Name : string.Empty;

            m_VariantIndices.Clear();
            for (int i = 0; i < m_Choices.Count; i++)
                m_VariantIndices.Add(0);
            m_Index = 0;
            RestorePreviousChoice();

            bool hasMaps = m_Choices.Count > 0;
            if (emptyState != null)
                emptyState.SetActive(!hasMaps);
            if (carousel != null)
                carousel.interactable = hasMaps;

            Refresh(0, false);
        }

        private void OnEnable()
        {
            if (carousel != null) {
                carousel.Stepped += Step;
                carousel.Submitted += Submit;
                carousel.Cancelled += Cancel;
            }
            if (view != null)
                view.PeekClicked += Step;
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
            if (view != null)
                view.PeekClicked -= Step;
            if (details != null)
                details.VariantClicked -= SelectVariant;

            Unbind(previousMap, OnPreviousMap);
            Unbind(nextMap, OnNextMap);
            Unbind(previousVariant, OnPreviousVariant);
            Unbind(nextVariant, OnNextVariant);
        }

        // Keeps gamepad/keyboard working after a click on empty space or a peek clears the selection.
        private void Update()
        {
            var es = EventSystem.current;
            if (es != null && es.isActiveAndEnabled && es.currentSelectedGameObject == null && carousel != null)
                es.SetSelectedGameObject(carousel.gameObject);
        }

        private void Step(int direction)
        {
            if (m_Choices.Count < 2 || SceneTransitioner.IsTransitioning)
                return;
            m_Index = CarouselIndex.Wrap(m_Index + direction, m_Choices.Count);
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
            SelectVariant(CarouselIndex.Wrap(m_VariantIndices[m_Index] + direction, choice.Variants.Count));
        }

        private void SelectVariant(int variantIndex)
        {
            var choice = Current;
            if (choice == null || SceneTransitioner.IsTransitioning || variantIndex == m_VariantIndices[m_Index])
                return;
            if (variantIndex < 0 || variantIndex >= choice.Variants.Count)
                return;

            m_VariantIndices[m_Index] = variantIndex;
            if (details != null)
                details.SetVariant(variantIndex);
            if (view != null)
                view.SetHero(choice.Variants[variantIndex].Preview, 0, true);
        }

        private void Submit()
        {
            var choice = Current;
            if (choice == null || SceneTransitioner.IsTransitioning)
                return;

            var variant = choice.Variants[m_VariantIndices[m_Index]];
            Debug.Log($"[MapSelect] Submitted '{variant.DisplayName}' ({variant.VariantName})", variant);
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

        private void Refresh(int direction, bool animate)
        {
            var choice = Current;
            if (choice == null)
                return;

            int count = m_Choices.Count;
            var previous = m_Choices[CarouselIndex.Wrap(m_Index - 1, count)];
            var following = m_Choices[CarouselIndex.Wrap(m_Index + 1, count)];
            var variant = choice.Variants[m_VariantIndices[m_Index]];

            if (view != null)
                view.Show(variant.Preview, PreviewOf(previous), previous.Map.DisplayName,
                    PreviewOf(following), following.Map.DisplayName, count > 1, direction, animate);
            if (details != null)
                details.Show(choice, m_VariantIndices[m_Index], animate);
        }

        private Sprite PreviewOf(MapChoice choice)
        {
            int index = m_Choices.IndexOf(choice);
            return choice.Variants[m_VariantIndices[index]].Preview;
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
                m_Index = i;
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
            view = GetComponentInChildren<MapCarouselView>(true);
            details = GetComponentInChildren<MapDetailsPanel>(true);
        }
#endif
    }
}
