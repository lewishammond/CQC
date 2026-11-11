using System;
using System.Collections;
using CQC.Game.GameModes;
using CQC.Game.Localization;
using TMPro;
using CQC.Game.UI.InputGlyphs;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>
    /// Flat game mode button: one leading icon and a label. Background and foreground (icon + label)
    /// colours are set per state (idle, highlighted, selected, disabled, locked) instead of Selectable's tint.
    /// A mode with a <see cref="GameModeDescription.TeamVariant"/> also shows a "&lt; SOLO &gt;" / "&lt; TEAMS &gt;" tag;
    /// Left/Right (or a click on the tag) flips it and <see cref="GameMode"/> becomes that version. Always starts on Solo.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Game Mode Select Button")]
    public sealed class GameModeSelectButton : Selectable, IPointerClickHandler, ISubmitHandler, ICancelHandler
    {
        [Serializable]
        public struct StateColors
        {
            public Color background;
            public Color foreground;

            public StateColors(Color background, Color foreground)
            {
                this.background = background;
                this.foreground = foreground;
            }
        }

        [Header("Parts")]
        [SerializeField] private Graphic background;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text label;
        [SerializeField, Tooltip("Shown while the mode is locked. Optional.")] private GameObject lockIcon;
        [SerializeField, Tooltip("\"< SOLO >\" / \"< TEAMS >\" switch, shown only for modes with a team version. Optional.")]
        private TMP_Text variantTag;
        [SerializeField, Tooltip("Solo / Teams tag words. Edit the text in the UI string table.")]
        private string soloKey = "GameModeSelect.Solo";
        [SerializeField] private string teamsKey = "GameModeSelect.Teams";

        [Header("Colours")]
        [SerializeField] private StateColors idle = new(Superficial35Palette.Ocean, Superficial35Palette.Ice);
        [SerializeField] private StateColors highlighted = new(Superficial35Palette.Cyan, Superficial35Palette.Black);
        [SerializeField] private StateColors selected = new(Superficial35Palette.Ice, Superficial35Palette.Black);
        [SerializeField] private StateColors disabled = new(Superficial35Palette.Plum, Superficial35Palette.Gray);
        [SerializeField, Tooltip("Focused while locked: still navigable so its details can be read, but it can't be pressed.")]
        private StateColors lockedHighlighted = new(Superficial35Palette.Charcoal, Superficial35Palette.Mist);
        [SerializeField, Min(0f)] private float fadeDuration = 0.08f;
        [SerializeField, Min(0f), Tooltip("How long the pressed colours show after a gamepad/keyboard submit.")]
        private float submitFlashDuration = 0.12f;

        [Header("Game Mode")]
        [SerializeField, Tooltip("The listed (solo) mode. Its team version, if any, is picked with Left/Right.")]
        private GameModeDescription gameMode;
        [SerializeField, Tooltip("Navigable and focusable, but drawn disabled and ignores presses.")]
        private bool locked;
        private bool m_HasSelection;
        private bool m_Teams;
        private RuleRowStepper m_MoveStepper;
        private ValueClickStepper m_ClickStepper;

        [Space]
        [SerializeField] private UnityEvent onClick = new();

        public UnityEvent OnClick => onClick;

        /// <summary>Raised when the button is highlighted by pointer or selected by navigation.</summary>
        public event Action<GameModeSelectButton> Focused;

        /// <summary>Raised when the button is clicked or submitted while unlocked.</summary>
        public event Action<GameModeSelectButton> Submitted;

        /// <summary>Raised on UI Cancel (gamepad East / Escape) while this button is selected.</summary>
        public event Action<GameModeSelectButton> Cancelled;

        /// <summary>Raised when the Solo / Teams switch flips; <see cref="GameMode"/> is the new version.</summary>
        public event Action<GameModeSelectButton> VariantChanged;

        private Coroutine m_SubmitFlash;

        /// <summary>The mode this button starts: the listed mode, or its team version while Teams is picked.</summary>
        public GameModeDescription GameMode => m_Teams && HasTeamVariant ? gameMode.TeamVariant : gameMode;

        /// <summary>The listed (solo) mode. Setting it resets the switch to Solo.</summary>
        public GameModeDescription ListedMode {
            get => gameMode;
            internal set {
                gameMode = value;
                m_Teams = false;
                RefreshVariantTag();
            }
        }

        /// <summary>Whether the mode has a team version, so the Solo / Teams switch shows.</summary>
        public bool HasTeamVariant => gameMode != null && gameMode.TeamVariant != null;

        /// <summary>Whether the switch is on Teams.</summary>
        public bool IsTeams => m_Teams && HasTeamVariant;

        /// <summary>True while <see cref="Submitted"/> is raised by a mouse click rather than gamepad/keyboard Submit.</summary>
        public bool PressedByPointer { get; private set; }

        public StateColors Idle { get => idle; set { idle = value; Refresh(); } }
        public StateColors Highlighted { get => highlighted; set { highlighted = value; Refresh(); } }
        public StateColors Selected { get => selected; set { selected = value; Refresh(); } }
        public StateColors Disabled { get => disabled; set { disabled = value; Refresh(); } }
        public bool Locked {
            get => locked;
            set {
                locked = value;
                if (lockIcon != null)
                    lockIcon.SetActive(locked);
                Refresh();
            }
        }

        public void SetContent(string text, Sprite iconSprite)
        {
            if (label != null)
                label.text = text;

            if (icon != null) {
                icon.sprite = iconSprite;
                icon.enabled = iconSprite != null;
            }
        }

        /// <summary>Flips the Solo / Teams switch (both directions flip it: there are only two).</summary>
        public void StepVariant(int direction)
        {
            if (!HasTeamVariant || direction == 0)
                return;
            m_Teams = !m_Teams;
            RefreshVariantTag();
            VariantChanged?.Invoke(this);
        }

        // Left/Right flip the switch (via RuleRowStepper, which also plays the step sound); never move focus sideways.
        public override void OnMove(AxisEventData eventData)
        {
            if (HasTeamVariant && eventData.moveDir is MoveDirection.Left or MoveDirection.Right)
                return;
            base.OnMove(eventData);
        }

        private void RefreshVariantTag()
        {
            bool show = HasTeamVariant;
            if (variantTag != null) {
                variantTag.gameObject.SetActive(show);
                if (show) {
                    string word = TextTables.Ui(m_Teams ? teamsKey : soloKey).ToUpperForLocale();
                    variantTag.text = $"<noparse><</noparse> {word} <noparse>></noparse>";
                }
                if (show && m_ClickStepper == null && Application.isPlaying) {
                    m_ClickStepper = variantTag.gameObject.AddComponent<ValueClickStepper>();
                    m_ClickStepper.Stepped += StepVariant;
                }
            }
            if (show && m_MoveStepper == null && Application.isPlaying) {
                m_MoveStepper = gameObject.AddComponent<RuleRowStepper>();
                m_MoveStepper.Stepped += StepVariant;
            }
            if (m_MoveStepper != null)
                m_MoveStepper.enabled = show;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;
            PressedByPointer = true;
            try {
                Press();
            } finally {
                PressedByPointer = false;
            }
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Press();

            // Submit (gamepad South / Enter) never enters Selectable's Pressed state, so flash it like Button does.
            if (!IsActive() || !IsInteractable() || locked)
                return;

            DoStateTransition(SelectionState.Pressed, false);
            if (m_SubmitFlash != null)
                StopCoroutine(m_SubmitFlash);
            m_SubmitFlash = StartCoroutine(FinishSubmitFlash());
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsActive())
                Cancelled?.Invoke(this);
        }

        private IEnumerator FinishSubmitFlash()
        {
            float elapsed = 0f;
            while (elapsed < submitFlashDuration) {
                elapsed += Time.unscaledDeltaTime;
                yield return null;
            }

            m_SubmitFlash = null;
            DoStateTransition(currentSelectionState, false);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            m_HasSelection = true;
            base.OnSelect(eventData);
            Focused?.Invoke(this);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            m_HasSelection = false;
            base.OnDeselect(eventData);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            // Hover moves the selection so mouse and keyboard/gamepad share one highlighted button.
            if (IsActive() && IsInteractable() && EventSystem.current != null && PointerHover.Allowed)
                EventSystem.current.SetSelectedGameObject(gameObject);
            Focused?.Invoke(this);
        }

        private void Press()
        {
            if (!IsActive() || !IsInteractable() || locked)
                return;

            UISystemProfilerApi.AddMarker("GameModeSelectButton.onClick", this);
            onClick.Invoke();
            Submitted?.Invoke(this);
        }

        protected override void Awake()
        {
            base.Awake();
            // Colours are driven per state here; Selectable's own tint would multiply on top.
            transition = Transition.None;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            // A button left under the pointer after keyboard/gamepad moved on isn't the focus any more.
            if (state == SelectionState.Highlighted && !m_HasSelection)
                state = SelectionState.Normal;

            base.DoStateTransition(state, instant);

            StateColors colors = locked
                ? state is SelectionState.Highlighted or SelectionState.Pressed or SelectionState.Selected ? lockedHighlighted : disabled
                : state switch {
                    SelectionState.Highlighted => highlighted,
                    SelectionState.Pressed => selected,
                    SelectionState.Selected => highlighted,
                    SelectionState.Disabled => disabled,
                    _ => idle
                };

            float duration = instant ? 0f : fadeDuration;
            Fade(background, colors.background, duration);
            Fade(icon, colors.foreground, duration);
            Fade(label, colors.foreground, duration);
            Fade(variantTag, colors.foreground, duration);
        }

        private static void Fade(Graphic graphic, Color color, float duration)
        {
            if (graphic == null)
                return;

            // CrossFadeColor tints the CanvasRenderer, which multiplies with Graphic.color, so keep that white.
            graphic.color = Color.white;
            graphic.CrossFadeColor(color, duration, true, true);
        }

        private void Refresh()
        {
            if (isActiveAndEnabled)
                DoStateTransition(currentSelectionState, true);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            transition = Transition.None;
            Refresh();
        }

        protected override void Reset()
        {
            base.Reset();
            transition = Transition.None;
            background = GetComponent<Graphic>();
            icon = transform.Find("Icon")?.GetComponent<Image>();
            label = GetComponentInChildren<TMP_Text>(true);
        }
#endif
    }
}
