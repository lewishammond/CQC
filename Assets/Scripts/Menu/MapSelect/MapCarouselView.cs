using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Hero preview and neighbour peeks. Two hero cards swap roles so the outgoing map slides out while the
    /// incoming one slides in from the side the player navigated toward.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Carousel View")]
    public sealed class MapCarouselView : MonoBehaviour
    {
        [Serializable]
        private sealed class HeroCard
        {
            public RectTransform root;
            public Image preview;

            [NonSerialized] public CanvasGroup group;
            [NonSerialized] public Vector2 home;
        }

        [Header("Hero")]
        [SerializeField, Tooltip("Two identical cards under a masked viewport.")] private HeroCard cardA = new();
        [SerializeField] private HeroCard cardB = new();

        [Header("Peeks")]
        [SerializeField] private MapPeek previousPeek;
        [SerializeField] private MapPeek nextPeek;

        [Header("Transition")]
        [SerializeField] private float slideOffset = 320f;
        [SerializeField, Min(0f)] private float slideDuration = 0.32f;
        [SerializeField, Min(0f), Tooltip("Used when only the preview changes, e.g. a different variant.")]
        private float crossfadeDuration = 0.2f;
        [SerializeField] private Ease slideEase = Ease.OutCubic;

        /// <summary>Raised with -1 or +1 when a peek is clicked.</summary>
        public event Action<int> PeekClicked;

        private HeroCard m_Front;
        private HeroCard m_Back;
        private Sequence m_Transition;

        private void Awake()
        {
            Init(cardA);
            Init(cardB);
            m_Front = cardA;
            m_Back = cardB;
            m_Back.group.alpha = 0f;
        }

        private void OnEnable()
        {
            if (previousPeek != null)
                previousPeek.Clicked += OnPeekClicked;
            if (nextPeek != null)
                nextPeek.Clicked += OnPeekClicked;
        }

        private void OnDisable()
        {
            if (previousPeek != null)
                previousPeek.Clicked -= OnPeekClicked;
            if (nextPeek != null)
                nextPeek.Clicked -= OnPeekClicked;
            Settle();
        }

        /// <summary>
        /// Shows <paramref name="hero"/> and its neighbours. <paramref name="direction"/> is -1/+1 to slide from that side,
        /// 0 to crossfade in place; <paramref name="animate"/> false snaps.
        /// </summary>
        public void Show(Sprite hero, Sprite previous, string previousName, Sprite next, string nextName,
            bool showPeeks, int direction, bool animate)
        {
            SetHero(hero, direction, animate);
            if (previousPeek != null)
                previousPeek.Show(previous, previousName, showPeeks, animate);
            if (nextPeek != null)
                nextPeek.Show(next, nextName, showPeeks, animate);
        }

        /// <summary>Changes only the hero image, crossfading in place.</summary>
        public void SetHero(Sprite hero, int direction, bool animate)
        {
            Settle();
            if (!animate) {
                Apply(m_Front, hero);
                return;
            }

            var incoming = m_Back;
            var outgoing = m_Front;
            m_Front = incoming;
            m_Back = outgoing;

            Apply(incoming, hero);
            incoming.root.SetAsLastSibling();
            Vector2 offset = new Vector2(direction * slideOffset, 0f);
            incoming.root.anchoredPosition = incoming.home + offset;
            incoming.group.alpha = 0f;

            float duration = direction == 0 ? crossfadeDuration : slideDuration;
            m_Transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            m_Transition.Insert(0f, incoming.group.DOFade(1f, duration).SetEase(slideEase));
            m_Transition.Insert(0f, incoming.root.DOAnchorPos(incoming.home, duration).SetEase(slideEase));
            m_Transition.Insert(0f, outgoing.group.DOFade(0f, duration).SetEase(slideEase));
            m_Transition.Insert(0f, outgoing.root.DOAnchorPos(outgoing.home - offset, duration).SetEase(slideEase));
        }

        private void OnPeekClicked(int direction) => PeekClicked?.Invoke(direction);

        // Finishes any running slide instantly so a new one starts from rest.
        private void Settle()
        {
            m_Transition?.Kill();
            m_Transition = null;
            if (m_Front == null)
                return;
            Reset(m_Front, 1f);
            Reset(m_Back, 0f);
        }

        private static void Reset(HeroCard card, float alpha)
        {
            card.group.alpha = alpha;
            card.root.anchoredPosition = card.home;
        }

        private static void Apply(HeroCard card, Sprite sprite)
        {
            if (card.preview == null)
                return;
            card.preview.sprite = sprite;
            card.preview.enabled = sprite != null;
        }

        private static void Init(HeroCard card)
        {
            card.group = card.root.TryGetComponent(out CanvasGroup group) ? group : card.root.gameObject.AddComponent<CanvasGroup>();
            card.home = card.root.anchoredPosition;
        }
    }
}
