using System;
using System.Collections;
using CQC.Game.Menu.GameModeSelect;
using TMPro;
using CQC.Game.UI.Palette;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// The map selector's single focus target. UI/Previous and UI/Next step between maps, Submit or a click picks the shown map,
    /// Cancel backs out. The name plate is coloured per state like <see cref="GameModeSelectButton"/>.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Carousel")]
    public sealed class MapCarousel : Selectable, IPointerClickHandler, ISubmitHandler, ICancelHandler, IScrollHandler
    {
        [Header("Parts")]
        [SerializeField] private Graphic plate;
        [SerializeField] private TMP_Text plateLabel;

        [Header("Colours")]
        [SerializeField] private GameModeSelectButton.StateColors idle = new(Superficial35Palette.Ocean, Superficial35Palette.Ice);
        [SerializeField] private GameModeSelectButton.StateColors highlighted = new(Superficial35Palette.Cyan, Superficial35Palette.Black);
        [SerializeField] private GameModeSelectButton.StateColors selected = new(Superficial35Palette.Ice, Superficial35Palette.Black);
        [SerializeField] private GameModeSelectButton.StateColors disabled = new(Superficial35Palette.Plum, Superficial35Palette.Gray);
        [SerializeField, Min(0f)] private float fadeDuration = 0.08f;
        [SerializeField, Min(0f), Tooltip("How long the pressed colours show after a gamepad/keyboard submit.")]
        private float submitFlashDuration = 0.12f;

        /// <summary>Raised with -1 (previous) or +1 (next) on horizontal navigation.</summary>
        public event Action<int> Stepped;
        public event Action Submitted;
        public event Action Cancelled;

        private Coroutine m_SubmitFlash;

        /// <summary>Steps to the previous (-1) or next (+1) map. Driven by left/right navigation and the mouse wheel.</summary>
        public void Step(int direction)
        {
            if (direction != 0 && IsActive() && IsInteractable())
                Stepped?.Invoke(direction > 0 ? 1 : -1);
        }

        public override void OnMove(AxisEventData eventData)
        {
            // Left/right browses maps (stick, D-pad, arrows, A/D), the same as stepping values on the other menus.
            if (eventData.moveDir is MoveDirection.Left or MoveDirection.Right) {
                Step(eventData.moveDir == MoveDirection.Right ? 1 : -1);
                eventData.Use();
                return;
            }
            base.OnMove(eventData);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Press();
        }

        public void OnSubmit(BaseEventData eventData)
        {
            Press();

            // Submit never enters Selectable's Pressed state, so flash it like GameModeSelectButton does.
            if (!IsActive() || !IsInteractable())
                return;

            DoStateTransition(SelectionState.Pressed, false);
            if (m_SubmitFlash != null)
                StopCoroutine(m_SubmitFlash);
            m_SubmitFlash = StartCoroutine(FinishSubmitFlash());
        }

        // Mouse wheel browses too: down/right is next, up/left is previous.
        public void OnScroll(PointerEventData eventData)
        {
            var delta = eventData.scrollDelta;
            float amount = Mathf.Abs(delta.x) > Mathf.Abs(delta.y) ? delta.x : -delta.y;
            Step(amount > 0f ? 1 : amount < 0f ? -1 : 0);
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsActive())
                Cancelled?.Invoke();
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

        private void Press()
        {
            if (!IsActive() || !IsInteractable())
                return;

            UISystemProfilerApi.AddMarker("MapCarousel.Submit", this);
            Submitted?.Invoke();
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

            var colors = state switch {
                SelectionState.Highlighted => highlighted,
                SelectionState.Pressed => selected,
                SelectionState.Selected => highlighted,
                SelectionState.Disabled => disabled,
                _ => idle
            };

            float duration = instant ? 0f : fadeDuration;
            Fade(plate, colors.background, duration);
            Fade(plateLabel, colors.foreground, duration);
        }

        private static void Fade(Graphic graphic, Color color, float duration)
        {
            if (graphic == null)
                return;

            // CrossFadeColor tints the CanvasRenderer, which multiplies with Graphic.color, so keep that white.
            graphic.color = Color.white;
            graphic.CrossFadeColor(color, duration, true, true);
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            transition = Transition.None;
            if (isActiveAndEnabled)
                DoStateTransition(currentSelectionState, true);
        }
#endif
    }
}
