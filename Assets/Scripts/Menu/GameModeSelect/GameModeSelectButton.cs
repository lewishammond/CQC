using System;
using System.Collections;
using CQC.Game.GameModes;
using TMPro;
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
        [SerializeField] private GameModeDescription gameMode;
        [SerializeField, Tooltip("Navigable and focusable, but drawn disabled and ignores presses.")]
        private bool locked;
        private bool m_HasSelection;

        [Space]
        [SerializeField] private UnityEvent onClick = new();

        public UnityEvent OnClick => onClick;

        /// <summary>Raised when the button is highlighted by pointer or selected by navigation.</summary>
        public event Action<GameModeSelectButton> Focused;

        /// <summary>Raised when the button is clicked or submitted while unlocked.</summary>
        public event Action<GameModeSelectButton> Submitted;

        /// <summary>Raised on UI Cancel (gamepad East / Escape) while this button is selected.</summary>
        public event Action<GameModeSelectButton> Cancelled;

        private Coroutine m_SubmitFlash;

        public GameModeDescription GameMode { get => gameMode; internal set => gameMode = value; }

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
            if (IsActive() && IsInteractable() && EventSystem.current != null)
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
