using System;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.UI.Palette;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CQC.Game.Menu.BotSetup
{
    /// <summary>
    /// One hangar bay on the Roster: a joined pilot, a bot, or open. Shows the ship that will fly from it over a deck
    /// light in the pilot's colour (team colour in team modes), with the name on a plate beneath. Focusable bays take the
    /// menu's Cyan focus: a frame round the bay and a Cyan name plate. <see cref="BotSetupController"/> sets navigation and
    /// decides what Submit does.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Bot Setup Slot")]
    public sealed class BotSetupSlot : Selectable, ISubmitHandler, ICancelHandler
    {
        [SerializeField, Tooltip("The bay's dark plate.")] private Image plate;
        [SerializeField, Tooltip("Cyan frame, shown while focused.")] private Image frame;
        [SerializeField, Tooltip("P1, BOT 2 or OPEN.")] private TMP_Text tagLabel;
        [SerializeField, Tooltip("The ship's preview sprite.")] private Image ship;
        [SerializeField, Tooltip("Shown instead of a ship in an open bay, or while the sprite loads.")] private TMP_Text emptyMark;
        [SerializeField, Tooltip("The deck light under the ship, in the slot's colour.")] private Image deck;
        [SerializeField] private Image namePlate;
        [SerializeField] private TMP_Text title;
        [SerializeField] private TMP_Text detail;
        [SerializeField, Tooltip("Fades open bays and plays the entrance.")] private CanvasGroup group;
        [SerializeField, Range(0f, 1f)] private float openAlpha = 0.4f;

        [Header("Colours")]
        [SerializeField] private Color plateColor = new(Superficial35Palette.Ink.r, Superficial35Palette.Ink.g, Superficial35Palette.Ink.b, 0.6f);
        [SerializeField] private Color namePlateColor = Superficial35Palette.Black;
        [SerializeField] private Color titleColor = Superficial35Palette.White;
        [SerializeField] private Color detailColor = Superficial35Palette.Mist;
        [SerializeField] private Color tagColor = Superficial35Palette.Mist;
        [SerializeField] private Color focusedPlate = Superficial35Palette.Cyan;
        [SerializeField] private Color focusedText = Superficial35Palette.Black;

        [Header("Motion")]
        [SerializeField, Min(0f)] private float entranceSlide = 18f;
        [SerializeField, Min(0f)] private float entranceDuration = 0.28f;
        [SerializeField, Range(1f, 1.15f), Tooltip("Settle when the bay's occupant changes (new team, difficulty).")]
        private float settleScale = 1.06f;
        [SerializeField, Min(0f)] private float settleDuration = 0.2f;

        /// <summary>Raised with -1 (left) or +1 (right) when the mouse clicks either side of the detail's arrows.</summary>
        public event Action<BotSetupSlot, int> Stepped;
        public event Action<BotSetupSlot> Focused;
        public event Action<BotSetupSlot> Submitted;
        public event Action<BotSetupSlot> Cancelled;

        private Color m_Accent;
        private bool m_Focused;
        private bool m_Open;
        private Tween m_Settle;

        private float TargetAlpha => m_Open && !(m_Focused && IsInteractable()) ? openAlpha : 1f;

        public void Set(string tagText, string titleText, string detailText, Color accentColor, Sprite shipSprite, bool open)
        {
            m_Accent = accentColor;
            m_Open = open;
            if (tagLabel != null)
                tagLabel.text = tagText;
            if (title != null)
                title.text = titleText;
            if (detail != null)
                detail.text = detailText;
            SetShip(shipSprite);
            Apply();
        }

        public void SetShip(Sprite sprite)
        {
            if (ship != null) {
                ship.sprite = sprite;
                ship.enabled = sprite != null;
            }
            if (emptyMark != null)
                emptyMark.gameObject.SetActive(sprite == null);
        }

        /// <summary>Menu entrance: fade and slide up, after <paramref name="delay"/>.</summary>
        public void PlayEntrance(float delay)
        {
            if (group == null)
                return;
            var content = (RectTransform)group.transform.GetChild(0);
            group.DOKill();
            content.DOKill();
            group.alpha = 0f;
            group.DOFade(TargetAlpha, entranceDuration).SetDelay(delay).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            content.anchoredPosition = new Vector2(0f, -entranceSlide);
            content.DOAnchorPosY(0f, entranceDuration).SetDelay(delay).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
        }

        /// <summary>A small settle when the occupant changes in place.</summary>
        public void PlaySettle()
        {
            if (group == null)
                return;
            var content = group.transform.GetChild(0);
            m_Settle?.Kill(true);
            content.localScale = Vector3.one * settleScale;
            m_Settle = content.DOScale(1f, settleDuration).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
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
            // The detail line carries the difficulty arrows; clicking either side of it steps.
            if (detail != null && Application.isPlaying)
                detail.gameObject.AddComponent<ValueClickStepper>().Stepped += direction => {
                    if (IsActive() && IsInteractable())
                        Stepped?.Invoke(this, direction);
                };
        }

        protected override void OnDestroy()
        {
            m_Settle?.Kill();
            base.OnDestroy();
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
            // An open bay is faded until focused, so its Add Bot plate reads when it is the one Submit acts on.
            if (group != null && !DOTween.IsTweening(group))
                group.alpha = TargetAlpha;
            if (plate != null)
                plate.color = plateColor;
            if (frame != null)
                frame.enabled = focused;
            if (deck != null)
                deck.color = m_Accent;
            if (namePlate != null)
                namePlate.color = focused ? focusedPlate : namePlateColor;
            SetColor(tagLabel, tagColor);
            SetColor(title, focused ? focusedText : titleColor);
            SetColor(detail, detailColor);
            if (emptyMark != null)
                emptyMark.color = m_Open ? tagColor : m_Accent;
        }

        private static void SetColor(TMP_Text text, Color color)
        {
            if (text != null)
                text.color = color;
        }
    }
}
