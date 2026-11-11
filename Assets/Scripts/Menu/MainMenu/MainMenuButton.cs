using System;
using CQC.Game.UI.InputGlyphs;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// A main menu entry: a pixel plate with a label, coloured per state like the game mode buttons (idle, focused,
    /// pressed, disabled) instead of Selectable's tint. Built in code by <see cref="MainMenuController"/>.
    /// </summary>
    [AddComponentMenu("")]
    public sealed class MainMenuButton : Selectable, IPointerClickHandler, ISubmitHandler
    {
        private MainMenuJuice m_Juice;
        private Image m_Plate;
        private TMP_Text m_Label;
        private TMP_Text m_Tag;
        private bool m_Focused;
        private Color? m_Accent;
        private Tween m_ColorTween;
        private Tween m_ScaleTween;

        /// <summary>Raised when the button is clicked or submitted.</summary>
        public event Action<MainMenuButton> Submitted;

        /// <summary>Raised when the button gains focus, by navigation or pointer.</summary>
        public event Action<MainMenuButton> Focused;

        public RectTransform Rect => (RectTransform)transform;

        internal void Init(MainMenuJuice juice, Image plate, TMP_Text label, TMP_Text tag)
        {
            m_Juice = juice;
            m_Plate = plate;
            m_Label = label;
            m_Tag = tag;
            transition = Transition.None;
            targetGraphic = plate;
            Refresh(false);
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button == PointerEventData.InputButton.Left)
                Press();
        }

        public void OnSubmit(BaseEventData eventData) => Press();

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            SetFocused(true);
        }

        public override void OnDeselect(BaseEventData eventData)
        {
            base.OnDeselect(eventData);
            SetFocused(false);
        }

        // Pointer hover moves focus, so mouse and pad never show two highlighted buttons.
        public override void OnPointerEnter(PointerEventData eventData)
        {
            base.OnPointerEnter(eventData);
            if (IsInteractable() && EventSystem.current != null && PointerHover.Allowed)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            m_ColorTween?.Kill();
            m_ScaleTween?.Kill();
            m_Focused = false;
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            Refresh(!instant);
        }

        private void Press()
        {
            if (!IsActive() || !IsInteractable() || m_Juice == null)
                return;
            m_ColorTween?.Kill();
            Apply(m_Juice.pressed);
            m_ColorTween = DOVirtual.DelayedCall(0.12f, () => Refresh(true), ignoreTimeScale: true).SetLink(gameObject);
            Submitted?.Invoke(this);
        }

        private void SetFocused(bool focused)
        {
            if (m_Focused == focused)
                return;
            m_Focused = focused;
            Refresh(true);
            if (!focused || m_Juice == null)
                return;
            m_ScaleTween?.Kill();
            transform.localScale = Vector3.one * m_Juice.FocusSettleFrom;
            m_ScaleTween = transform.DOScale(1f, m_Juice.focusBrackets.partIn).SetEase(Ease.OutCubic)
                .SetUpdate(true).SetLink(gameObject);
            Focused?.Invoke(this);
        }

        /// <summary>
        /// Replaces Cyan as the button's colour (e.g. Danger for an entry that can't be used): idle text takes it, and
        /// focus fills the plate with it under the usual dark text. Null restores the default.
        /// </summary>
        internal Color? Accent {
            get => m_Accent;
            set {
                m_Accent = value;
                Refresh(false);
            }
        }

        private void Refresh(bool animate)
        {
            if (m_Juice == null || m_Plate == null)
                return;
            var colors = !IsInteractable() ? m_Juice.disabled : m_Focused ? m_Juice.focused : m_Juice.idle;
            if (m_Accent.HasValue && IsInteractable())
                colors = m_Focused
                    ? new MenuButtonColors(m_Accent.Value, colors.foreground)
                    : new MenuButtonColors(colors.background, m_Accent.Value);
            float plateAlpha = m_Focused && IsInteractable() ? 1f : m_Juice.idlePlateAlpha;
            m_ColorTween?.Kill();
            if (!animate || m_Juice.colorFade <= 0f) {
                Apply(colors, plateAlpha);
                return;
            }
            var fromBack = m_Plate.color;
            var fromFore = m_Label.color;
            m_ColorTween = DOVirtual.Float(0f, 1f, m_Juice.colorFade, t => {
                var back = Color.Lerp(fromBack, colors.background, t);
                back.a = Mathf.Lerp(fromBack.a, plateAlpha, t);
                SetColors(back, Color.Lerp(fromFore, colors.foreground, t));
            }).SetUpdate(true).SetLink(gameObject);
        }

        private void Apply(MenuButtonColors colors, float plateAlpha = 1f)
        {
            var back = colors.background;
            back.a = plateAlpha;
            SetColors(back, colors.foreground);
        }

        private void SetColors(Color background, Color foreground)
        {
            m_Plate.color = background;
            m_Label.color = foreground;
            if (m_Tag != null)
                m_Tag.color = foreground;
        }
    }
}
