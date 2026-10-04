using System;
using System.Collections;
using CQC.Game.GameModes;
using TMPro;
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
    public sealed class GameModeSelectButton : Selectable, IPointerClickHandler, ISubmitHandler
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

        [Header("Colours")]
        [SerializeField] private StateColors idle = new(new Color32(0x1C, 0x4A, 0x5C, 0xFF), new Color32(0xD2, 0xF4, 0xFA, 0xFF));
        [SerializeField] private StateColors highlighted = new(new Color32(0x5B, 0xB0, 0xC0, 0xFF), new Color32(0x0A, 0x0A, 0x0A, 0xFF));
        [SerializeField] private StateColors selected = new(new Color32(0xE8, 0xF6, 0xF8, 0xFF), new Color32(0x0A, 0x0A, 0x0A, 0xFF));
        [SerializeField] private StateColors disabled = new(new Color32(0x2A, 0x33, 0x38, 0xFF), new Color32(0x5A, 0x66, 0x6B, 0xFF));
        [SerializeField, Tooltip("Focused while locked: still navigable so its details can be read, but it can't be pressed.")]
        private StateColors lockedHighlighted = new(new Color32(0x4A, 0x55, 0x5A, 0xFF), new Color32(0xB4, 0xBE, 0xC2, 0xFF));
        [SerializeField, Min(0f)] private float fadeDuration = 0.08f;
        [SerializeField, Min(0f), Tooltip("How long the pressed colours show after a gamepad/keyboard submit.")]
        private float submitFlashDuration = 0.12f;

        [Header("Game Mode")]
        [SerializeField] private GameModeDescription gameMode;
        [SerializeField, Tooltip("Navigable and focusable, but drawn disabled and ignores presses.")]
        private bool locked;

        [Space]
        [SerializeField] private UnityEvent onClick = new();

        public UnityEvent OnClick => onClick;

        /// <summary>Raised when the button is highlighted by pointer or selected by navigation.</summary>
        public event Action<GameModeSelectButton> Focused;

        /// <summary>Raised when the button is clicked or submitted while unlocked.</summary>
        public event Action<GameModeSelectButton> Submitted;

        private Coroutine m_SubmitFlash;

        public GameModeDescription GameMode { get => gameMode; internal set => gameMode = value; }

        public StateColors Idle { get => idle; set { idle = value; Refresh(); } }
        public StateColors Highlighted { get => highlighted; set { highlighted = value; Refresh(); } }
        public StateColors Selected { get => selected; set { selected = value; Refresh(); } }
        public StateColors Disabled { get => disabled; set { disabled = value; Refresh(); } }
        public bool Locked { get => locked; set { locked = value; Refresh(); } }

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
            if (eventData.button == PointerEventData.InputButton.Left)
                Press();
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
            base.OnSelect(eventData);
            Focused?.Invoke(this);
        }

        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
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
