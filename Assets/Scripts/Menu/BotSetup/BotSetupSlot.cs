using System;
using CQC.Game.UI.Palette;
using TMPro;
using CQC.Game.Menu.GameModeSelect;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// One match slot on the Bot Setup roster: a joined pilot, a bot, or open. Bot slots can be focused like a menu row
    /// (Up/Down navigation is set by <see cref="BotSetupController"/>); Left/Right then changes that bot's difficulty.
    /// Focused slots take the menu's highlighted colours.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Bot Setup Slot")]
    public sealed class BotSetupSlot : Selectable, ISubmitHandler, ICancelHandler
    {
        [SerializeField] private Image plate;
        [SerializeField, Tooltip("Strip down the left edge in the slot's colour.")] private Image accent;
        [SerializeField, Tooltip("P1, BOT or OPEN.")] private TMP_Text tagLabel;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text detail;
        [SerializeField, Tooltip("Faded while the slot is open.")] private CanvasGroup group;
        [SerializeField, Range(0f, 1f)] private float openAlpha = 0.45f;
        [SerializeField] private Color focusedPlate = Superficial35Palette.Cyan;
        [SerializeField] private Color focusedText = Superficial35Palette.Black;

        /// <summary>Raised with -1 (left) or +1 (right) while focused.</summary>
        public event Action<BotSetupSlot, int> Stepped;
        public event Action<BotSetupSlot> Focused;
        public event Action<BotSetupSlot> Submitted;
        public event Action<BotSetupSlot> Cancelled;

        private Color m_Plate;
        private Color m_Accent;
        private Color m_Title;
        private Color m_Detail;
        private bool m_Focused;

        public void Set(string tagText, string titleText, string detailText, Color plateColor, Color accentColor,
            Color titleColor, Color detailColor, bool open)
        {
            m_Plate = plateColor;
            m_Accent = accentColor;
            m_Title = titleColor;
            m_Detail = detailColor;
            if (tagLabel != null)
                tagLabel.text = tagText;
            if (title != null)
                title.text = titleText;
            if (detail != null)
                detail.text = detailText;
            if (group != null)
                group.alpha = open ? openAlpha : 1f;
            Apply();
        }

        public override void OnMove(AxisEventData eventData)
        {
            if (eventData.moveDir is MoveDirection.Left or MoveDirection.Right) {
                Stepped?.Invoke(this, eventData.moveDir == MoveDirection.Right ? 1 : -1);
                eventData.Use();
                return;
            }
            base.OnMove(eventData);
        }

        public override void OnSelect(BaseEventData eventData)
        {
            base.OnSelect(eventData);
            Focused?.Invoke(this);
        }

        public void OnSubmit(BaseEventData eventData)
        {
            if (IsActive() && IsInteractable())
                Submitted?.Invoke(this);
        }

        public void OnCancel(BaseEventData eventData)
        {
            if (IsActive())
                Cancelled?.Invoke(this);
        }

        protected override void Awake()
        {
            base.Awake();
            // Colours are driven per state here; Selectable's own tint would multiply on top.
            transition = Transition.None;
            // The detail line carries the difficulty arrows; clicking either side of it steps, like Left/Right.
            if (detail != null && Application.isPlaying)
                detail.gameObject.AddComponent<ValueClickStepper>().Stepped += direction => {
                    if (IsActive() && IsInteractable())
                        Stepped?.Invoke(this, direction);
                };
        }

        protected override void DoStateTransition(SelectionState state, bool instant)
        {
            base.DoStateTransition(state, instant);
            m_Focused = state is SelectionState.Selected or SelectionState.Highlighted or SelectionState.Pressed;
            Apply();
        }

        private void Apply()
        {
            bool focused = m_Focused && IsInteractable();
            if (plate != null)
                plate.color = focused ? focusedPlate : m_Plate;
            if (accent != null)
                accent.color = focused ? focusedText : m_Accent;
            SetColor(tagLabel, focused ? focusedText : m_Accent);
            SetColor(title, focused ? focusedText : m_Title);
            SetColor(detail, focused ? focusedText : m_Detail);
        }

        private static void SetColor(TMP_Text text, Color color)
        {
            if (text != null)
                text.color = color;
        }
    }
}
