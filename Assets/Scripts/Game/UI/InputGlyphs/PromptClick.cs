using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>
    /// Makes a hint-bar prompt clickable, so the mouse can do whatever the prompt's button does. Submit and Cancel go to
    /// the focused control (as the button would); anything else calls <see cref="OnClick"/>. Focus is put back first,
    /// since the click itself clears it.
    /// </summary>
    [RequireComponent(typeof(TMP_Text)), DisallowMultipleComponent]
    public sealed class PromptClick : MonoBehaviour, IPointerClickHandler, IPointerEnterHandler, IPointerExitHandler
    {
        public enum Target
        {
            /// <summary>Sends Submit to the focused control.</summary>
            SubmitFocused,
            /// <summary>Sends Cancel to the focused control.</summary>
            CancelFocused,
            /// <summary>Invokes <see cref="OnClick"/>.</summary>
            Event,
        }

        [SerializeField] private Target target = Target.Event;
        [SerializeField, Tooltip("Called on click when Target is Event.")] private UnityEvent onClick = new();
        [SerializeField, Tooltip("Text colour while hovered.")] private Color hoverColor = Superficial35Palette.White;

        private TMP_Text m_Text;
        private Color m_Color;
        private bool m_Hovered;
        private GameObject m_LastFocused;

        public UnityEvent OnClick => onClick;

        /// <summary>Sets the target from code, for prompts built at runtime.</summary>
        public void Configure(Target clickTarget) => target = clickTarget;

        private void Awake()
        {
            m_Text = GetComponent<TMP_Text>();
            m_Text.raycastTarget = true;
        }

        private void OnDisable() => SetHovered(false);

        // A click on a prompt counts as a background click, which clears the selection before the click arrives; the
        // control that was focused just before is the one the prompt's button would have acted on.
        private void LateUpdate()
        {
            var es = EventSystem.current;
            var selected = es != null ? es.currentSelectedGameObject : null;
            if (selected != null)
                m_LastFocused = selected;
        }

        public void OnPointerClick(PointerEventData eventData)
        {
            if (eventData.button != PointerEventData.InputButton.Left)
                return;

            var es = EventSystem.current;
            var focused = es != null && es.currentSelectedGameObject != null ? es.currentSelectedGameObject : m_LastFocused;
            if (es != null && focused != null && focused.activeInHierarchy)
                es.SetSelectedGameObject(focused);

            if (target == Target.Event) {
                onClick.Invoke();
                return;
            }

            if (es == null || focused == null || !focused.activeInHierarchy)
                return;
            var data = new BaseEventData(es);
            if (target == Target.SubmitFocused)
                ExecuteEvents.Execute(focused, data, ExecuteEvents.submitHandler);
            else
                ExecuteEvents.Execute(focused, data, ExecuteEvents.cancelHandler);
        }

        public void OnPointerEnter(PointerEventData eventData) => SetHovered(PointerHover.Allowed);

        public void OnPointerExit(PointerEventData eventData) => SetHovered(false);

        private void SetHovered(bool hovered)
        {
            if (m_Text == null || hovered == m_Hovered)
                return;
            m_Hovered = hovered;
            if (hovered) {
                m_Color = m_Text.color;
                m_Text.color = hoverColor;
            } else {
                m_Text.color = m_Color;
            }
        }
    }
}
