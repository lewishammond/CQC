using CQC.Game.GameModes;
using CQC.Game.Playlists;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>Shows the highlighted game mode: banner animation, name, objective, info cells and description (the extended one when set).</summary>
    [AddComponentMenu("CQC/Menu/Game Mode Details Panel")]
    public sealed class GameModeDetailsPanel : MonoBehaviour
    {
        [Header("Header")]
        [SerializeField, Tooltip("Finds each mode's implementation; modes with the Teams Required rule show as Teams.")]
        private GameModeImplementationRegistry implementationRegistry;
        [SerializeField] private SpriteFlipbook banner;
        [SerializeField] private Image icon;
        [SerializeField] private TMP_Text title;
        [SerializeField, Tooltip("Shows ExtendedDescription, falling back to the short Description.")]
        private TMP_Text description;

        [Header("Backdrop")]
        [SerializeField, Tooltip("Full-screen copy of the banner animation behind the menu. Optional.")]
        private SpriteFlipbook backdrop;
        [SerializeField, Tooltip("Envelope Parent fitter on the backdrop; its aspect follows the animation's frames.")]
        private AspectRatioFitter backdropFitter;
        [SerializeField, Tooltip("Fades the backdrop in when the shown mode changes.")] private CanvasGroup backdropGroup;
        [SerializeField, Min(0f)] private float backdropFadeDuration = 0.35f;
        [SerializeField, Tooltip("Menu background re-coloured with the shown mode's theme colour. Optional.")]
        private MenuBackgroundTint backgroundTint;

        [Header("Info")]
        [SerializeField] private TMP_Text winCondition;
        [SerializeField] private TMP_Text players;
        [SerializeField] private TMP_Text format;
        [SerializeField, Tooltip("Label/value pairs filled from GameModeDescription.Details, in order.")]
        private TMP_Text[] detailLabels = new TMP_Text[0];
        [SerializeField] private TMP_Text[] detailValues = new TMP_Text[0];
        [SerializeField, Tooltip("Format cell for team modes. Edit the text in the UI string table.")] private LocalizedString teamsFormatText = new();
        [SerializeField, Tooltip("Format cell for single-player modes. Edit the text in the UI string table.")] private LocalizedString soloFormatText = new();
        [SerializeField, Tooltip("Format cell for everyone-for-themselves modes. Edit the text in the UI string table.")] private LocalizedString freeForAllFormatText = new();
        [SerializeField, Tooltip("Value shown in detail cells the mode doesn't fill. Edit the text in the UI string table.")] private LocalizedString missingDetailTextText = new();

        [Header("Locked")]
        [SerializeField, Tooltip("Grey cover shown over the banner when the mode isn't in this build.")]
        private GameObject lockedOverlay;
        [SerializeField] private TMP_Text lockedMessage;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString lockedTextText = new();
        [SerializeField, Tooltip("\"Press Enter to start\" hint; hidden while the shown mode can't be played.")]
        private GameObject startPrompt;

        [Header("Transition")]
        [SerializeField, Tooltip("Parts that fade and slide in, in stagger order, when the shown mode changes.")]
        private RectTransform[] transitionParts = new RectTransform[0];
        [SerializeField] private Vector2 transitionOffset = new Vector2(0f, -18f);
        [SerializeField, Min(0f)] private float transitionDuration = 0.28f;
        [SerializeField, Min(0f)] private float transitionStagger = 0.04f;
        [SerializeField] private Ease transitionEase = Ease.OutCubic;

        [Header("Preview")]
        [SerializeField, Tooltip("Shown on enable, before anything is highlighted.")]
        private GameModeDescription initialMode;

        private GameModeDescription m_Shown;
        private CanvasGroup[] m_PartGroups;
        private Vector2[] m_PartPositions;
        private Sequence m_Transition;

        private void Awake()
        {
            m_PartGroups = new CanvasGroup[transitionParts.Length];
            m_PartPositions = new Vector2[transitionParts.Length];
            for (int i = 0; i < transitionParts.Length; i++) {
                var part = transitionParts[i];
                if (part == null)
                    continue;
                m_PartGroups[i] = part.TryGetComponent(out CanvasGroup group) ? group : part.gameObject.AddComponent<CanvasGroup>();
                m_PartPositions[i] = part.anchoredPosition;
            }
        }

        private void OnEnable()
        {
            if (initialMode != null)
                Show(initialMode);
        }

        private void OnDisable() => ResetTransition();

        public void Show(GameModeDescription mode)
        {
            if (mode == null || mode == m_Shown)
                return;
            bool animate = m_Shown != null;
            m_Shown = mode;

            if (banner != null)
                banner.SetAnimation(mode.Animation);
            ShowBackdrop(mode, animate);
            if (backgroundTint != null)
                backgroundTint.SetTheme(mode.ThemeColor, animate);
            if (icon != null) {
                icon.sprite = mode.Icon;
                icon.enabled = mode.Icon != null;
            }
            Set(title, mode.Name);
            Set(description, string.IsNullOrWhiteSpace(mode.ExtendedDescription) ? mode.Description : mode.ExtendedDescription);
            Set(winCondition, mode.WinCondition);
            Set(players, PlaylistRules.RangeOf(mode).ToDisplayString());
            Set(format, FormatOf(mode));

            var details = mode.Details;
            for (int i = 0; i < detailValues.Length; i++) {
                bool has = i < details.Count;
                Set(i < detailLabels.Length ? detailLabels[i] : null, has ? details[i].Label : string.Empty);
                Set(detailValues[i], has ? details[i].Value : missingDetailTextText.Resolve());
            }

            string lockReason = GamemodePopulator.LockReason(mode);
            bool locked = lockReason != null;
            if (lockedOverlay != null)
                lockedOverlay.SetActive(locked);
            if (startPrompt != null)
                startPrompt.SetActive(!locked);
            if (locked)
                Set(lockedMessage, mode.IsAvailableInCurrentRelease ? lockReason : lockedTextText.Resolve());

            if (animate)
                PlayTransition();
        }

        private void ShowBackdrop(GameModeDescription mode, bool animate)
        {
            if (backdrop == null)
                return;
            var animation = mode.Animation;
            backdrop.SetAnimation(animation);
            if (backdropFitter != null && animation != null && animation.FrameCount > 0 && animation.Frames[0] != null) {
                var rect = animation.Frames[0].rect;
                if (rect.height > 0f)
                    backdropFitter.aspectRatio = rect.width / rect.height;
            }
            if (backdropGroup == null)
                return;
            backdropGroup.DOKill();
            if (animate) {
                backdropGroup.alpha = 0f;
                backdropGroup.DOFade(1f, backdropFadeDuration).SetEase(transitionEase).SetUpdate(true).SetLink(gameObject);
            } else {
                backdropGroup.alpha = 1f;
            }
        }

        private void PlayTransition()
        {
            ResetTransition();
            m_Transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            for (int i = 0; i < transitionParts.Length; i++) {
                var part = transitionParts[i];
                if (part == null)
                    continue;
                var group = m_PartGroups[i];
                group.alpha = 0f;
                part.anchoredPosition = m_PartPositions[i] + transitionOffset;
                float at = i * transitionStagger;
                m_Transition.Insert(at, group.DOFade(1f, transitionDuration).SetEase(transitionEase));
                m_Transition.Insert(at, part.DOAnchorPos(m_PartPositions[i], transitionDuration).SetEase(transitionEase));
            }
        }

        private void ResetTransition()
        {
            m_Transition?.Kill();
            m_Transition = null;
            for (int i = 0; i < transitionParts.Length; i++) {
                if (transitionParts[i] == null)
                    continue;
                m_PartGroups[i].alpha = 1f;
                transitionParts[i].anchoredPosition = m_PartPositions[i];
            }
        }

        private string FormatOf(GameModeDescription mode)
        {
            if (implementationRegistry != null && implementationRegistry.UsesTeams(mode))
                return teamsFormatText.Resolve();
            return mode.MaxPlayers == 1 ? soloFormatText.Resolve() : freeForAllFormatText.Resolve();
        }

        private static void Set(TMP_Text text, string value)
        {
            if (text != null)
                text.text = value;
        }
    }
}
