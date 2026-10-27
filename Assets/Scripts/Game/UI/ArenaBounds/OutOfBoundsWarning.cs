using CQC.Game.Arena;
using CQC.Game.GameModes;
using CQC.Game.Localization;
using CQC.Game.UI.Palette;
using DG.Tweening;
using Game.Player;
using TMPro;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.ArenaBounds
{
    /// <summary>
    /// "LEAVING ARENA" plus a rolling self-destruct countdown in one player's split view, shown while that player's
    /// ship is outside the arena. Lives on the shared split-screen player UI so every mode gets it; built in code from
    /// <see cref="ArenaBoundsJuice"/>. Headline in a title plate that hugs it, the countdown on a faint plate below.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class OutOfBoundsWarning : MonoBehaviour
    {
        private const float ShadowDrop = 8f;
        private const float PanelAlpha = 0.6f;
        private const float DigitGap = 12f;
        private const int MaxCachedSeconds = 99;

        [NoAutoStaticsCleanup] private static readonly string[] s_Digits = BuildDigits();

        [SerializeField] private ArenaBoundsJuice juice;

        private int m_ShipId = -1;
        private MatchContext m_Context;
        private bool m_Showing;
        private float m_Deadline;
        private int m_ShownSeconds = -1;

        private RectTransform m_Content;
        private CanvasGroup m_TitleGroup;
        private CanvasGroup m_LineGroup;
        private RectTransform m_TitlePlate;
        private Image m_TitleShadow;
        private TextMeshProUGUI m_Title;
        private RectTransform m_LinePlate;
        private TextMeshProUGUI m_Line;
        private RectTransform m_Slot;
        private TextMeshProUGUI m_Digit;
        private TextMeshProUGUI m_IncomingDigit;

        /// <summary>Shows the warning for this player's ship.</summary>
        public void AssignToPlayer(IPlayer player)
        {
            m_ShipId = player != null ? player.PlayerID : -1;
            Hide(instant: true);
        }

        private void Awake()
        {
            if (juice == null)
            {
                Debug.LogError($"{nameof(OutOfBoundsWarning)} needs an {nameof(ArenaBoundsJuice)}.", this);
                enabled = false;
                return;
            }
            Build();
            Hide(instant: true);
        }

        private void OnDestroy()
        {
            DOTween.Kill(this);
            if (m_Context != null)
                m_Context.ShipOutOfBoundsChanged -= OnOutOfBoundsChanged;
        }

        private void Update()
        {
            // The match context belongs to the level scene, which can arrive after this HUD.
            if (m_Context == null && MatchContext.TryGetInstance(out m_Context))
                m_Context.ShipOutOfBoundsChanged += OnOutOfBoundsChanged;

            if (!m_Showing)
                return;
            int seconds = Mathf.Clamp(Mathf.CeilToInt(m_Deadline - Time.time), 0, MaxCachedSeconds);
            if (seconds != m_ShownSeconds)
                ShowSeconds(seconds, roll: m_ShownSeconds >= 0);
        }

        private void OnOutOfBoundsChanged(ShipOutOfBoundsEvent change)
        {
            if (change.ShipId != m_ShipId)
                return;
            if (change.IsOutside)
                Show(change.Deadline);
            else
                Hide(instant: false);
        }

        private void Show(float deadline)
        {
            m_Deadline = deadline;
            m_Showing = true;
            m_ShownSeconds = -1;
            m_Title.text = TextTables.Ui("ArenaBounds.Leaving").ToUpperForLocale();
            m_Line.text = TextTables.Ui("ArenaBounds.SelfDestructIn").ToUpperForLocale();
            Layout();
            ShowSeconds(Mathf.Clamp(Mathf.CeilToInt(deadline - Time.time), 0, MaxCachedSeconds), roll: false);

            DOTween.Kill(this);
            var j = juice;
            PartIn(m_TitleGroup, 0f, j);
            PartIn(m_LineGroup, j.partStagger, j);
        }

        private void Hide(bool instant)
        {
            m_Showing = false;
            if (m_TitleGroup == null)
                return;
            DOTween.Kill(this);
            if (instant)
            {
                m_TitleGroup.alpha = m_LineGroup.alpha = 0f;
                return;
            }
            PartOut(m_LineGroup, 0f);
            PartOut(m_TitleGroup, juice.partStagger);
        }

        private void ShowSeconds(int seconds, bool roll)
        {
            var j = juice;
            m_ShownSeconds = seconds;
            bool final = seconds <= j.finalSeconds;
            Color color = Superficial35PaletteUtility.Get(final ? j.digitFinal : j.digit);
            float settle = final ? j.finalSettleScale : j.digitSettleScale;

            if (!roll)
            {
                m_Digit.text = s_Digits[seconds];
                m_Digit.color = color;
                m_Digit.rectTransform.anchoredPosition = Vector2.zero;
                m_IncomingDigit.text = string.Empty;
                return;
            }

            // The old digit rolls down out of the slot as the new one rolls in from above.
            float height = m_Slot.sizeDelta.y;
            m_IncomingDigit.text = s_Digits[seconds];
            m_IncomingDigit.color = color;
            m_IncomingDigit.rectTransform.anchoredPosition = new Vector2(0f, height);
            Tween(m_IncomingDigit.rectTransform.DOAnchorPosY(0f, j.settleSeconds).SetEase(Ease.OutCubic));
            Tween(m_Digit.rectTransform.DOAnchorPosY(-height, j.settleSeconds).SetEase(Ease.OutCubic));
            (m_Digit, m_IncomingDigit) = (m_IncomingDigit, m_Digit);

            m_Slot.localScale = Vector3.one * settle;
            Tween(m_Slot.DOScale(1f, j.settleSeconds).SetEase(Ease.OutCubic));
            if (final)
            {
                m_TitlePlate.localScale = Vector3.one * j.digitSettleScale;
                Tween(m_TitlePlate.DOScale(1f, j.settleSeconds).SetEase(Ease.OutCubic));
            }
        }

        private void PartIn(CanvasGroup part, float delay, ArenaBoundsJuice j)
        {
            var rt = (RectTransform)part.transform;
            float homeY = rt.anchoredPosition.y;
            part.alpha = 0f;
            rt.anchoredPosition = new Vector2(rt.anchoredPosition.x, homeY - j.partSlide);
            Tween(part.DOFade(1f, j.partIn).SetDelay(delay).SetEase(Ease.OutCubic));
            Tween(rt.DOAnchorPosY(homeY, j.partIn).SetDelay(delay).SetEase(Ease.OutCubic));
        }

        private void PartOut(CanvasGroup part, float delay)
        {
            Tween(part.DOFade(0f, juice.partOut).SetDelay(delay).SetEase(Ease.InCubic));
        }

        private void Tween(Tween tween) => tween.SetId(this).SetUpdate(true).SetLink(gameObject);

        // ---- Building ------------------------------------------------------------------------------------------------

        private void Build()
        {
            var j = juice;
            var root = (RectTransform)transform;
            m_Content = CreateRect("Content", root, Vector2.zero);
            m_Content.anchorMin = m_Content.anchorMax = new Vector2(0.5f, j.viewHeight);

            // Headline: a title plate that hugs the text, with a dark shadow plate under it.
            m_TitleGroup = CreateRect("Title", m_Content, Vector2.zero).gameObject.AddComponent<CanvasGroup>();
            m_TitleGroup.blocksRaycasts = m_TitleGroup.interactable = false;
            m_TitleShadow = CreatePlate("Shadow", m_TitleGroup.transform, Superficial35Palette.Black, PanelAlpha, j.plateSprite);
            m_TitlePlate = CreatePlate("Plate", m_TitleGroup.transform, Superficial35PaletteUtility.Get(j.titlePlate), 1f,
                j.plateSprite).rectTransform;
            m_Title = CreateText("Text", m_TitlePlate, j.headingFont, j.titleSize, Superficial35PaletteUtility.Get(j.titleText));
            m_Title.alignment = TextAlignmentOptions.CenterGeoAligned;

            // Self-destruct line and rolling digits on a faint plate.
            m_LineGroup = CreateRect("Countdown", m_Content, Vector2.zero).gameObject.AddComponent<CanvasGroup>();
            m_LineGroup.blocksRaycasts = m_LineGroup.interactable = false;
            m_LinePlate = CreatePlate("Plate", m_LineGroup.transform, Superficial35Palette.BackgroundElevated, PanelAlpha,
                j.plateSprite).rectTransform;
            m_Line = CreateText("Text", m_LineGroup.transform, j.bodyFont, j.lineSize, Superficial35PaletteUtility.Get(j.lineText));
            m_Line.alignment = TextAlignmentOptions.MidlineRight;
            m_Slot = new GameObject("Slot", typeof(RectTransform), typeof(RectMask2D)).GetComponent<RectTransform>();
            m_Slot.SetParent(m_LineGroup.transform, false);
            m_Slot.sizeDelta = new Vector2(j.digitSize * 1.3f, j.digitSize * 1.2f);
            m_Digit = CreateText("Digit", m_Slot, j.headingFont, j.digitSize, Color.white);
            m_IncomingDigit = CreateText("Incoming Digit", m_Slot, j.headingFont, j.digitSize, Color.white);
            foreach (var digit in new[] { m_Digit, m_IncomingDigit })
            {
                digit.alignment = TextAlignmentOptions.CenterGeoAligned;
                digit.rectTransform.sizeDelta = m_Slot.sizeDelta;
            }
        }

        // Sizes the plates around the current (localised) text.
        private void Layout()
        {
            var j = juice;
            Vector2 titleSize = m_Title.GetPreferredValues(m_Title.text) + j.titlePadding * 2f;
            m_Title.rectTransform.sizeDelta = titleSize;
            m_TitlePlate.sizeDelta = titleSize;
            m_TitleShadow.rectTransform.sizeDelta = titleSize;
            m_TitleShadow.rectTransform.anchoredPosition = new Vector2(0f, -ShadowDrop);
            ((RectTransform)m_TitleGroup.transform).anchoredPosition = new Vector2(0f, titleSize.y * 0.5f);

            float lineWidth = m_Line.GetPreferredValues(m_Line.text).x;
            float slotWidth = m_Slot.sizeDelta.x;
            float height = m_Slot.sizeDelta.y;
            float total = lineWidth + DigitGap + slotWidth;
            m_Line.rectTransform.sizeDelta = new Vector2(lineWidth, height);
            m_Line.rectTransform.anchoredPosition = new Vector2(-total * 0.5f + lineWidth * 0.5f, 0f);
            m_Slot.anchoredPosition = new Vector2(total * 0.5f - slotWidth * 0.5f, 0f);
            m_LinePlate.sizeDelta = new Vector2(total + j.titlePadding.x * 2f, height + j.titlePadding.y * 2f);
            ((RectTransform)m_LineGroup.transform).anchoredPosition =
                new Vector2(0f, -j.lineGap - m_LinePlate.sizeDelta.y * 0.5f);
        }

        private static RectTransform CreateRect(string objectName, Transform parent, Vector2 size)
        {
            var rt = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rt.SetParent(parent, false);
            rt.sizeDelta = size;
            return rt;
        }

        private static Image CreatePlate(string objectName, Transform parent, Color color, float alpha, Sprite sprite)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            color.a = alpha;
            image.color = color;
            image.raycastTarget = false;
            image.sprite = sprite;
            image.type = sprite != null ? Image.Type.Sliced : Image.Type.Simple;
            // Native pixel size, so outlines match the menus' 4px frames.
            image.pixelsPerUnitMultiplier = 1f;
            return image;
        }

        private static TextMeshProUGUI CreateText(string objectName, Transform parent, TMP_FontAsset font, float size, Color color)
        {
            var go = new GameObject(objectName, typeof(RectTransform), typeof(TextMeshProUGUI));
            go.transform.SetParent(parent, false);
            var text = go.GetComponent<TextMeshProUGUI>();
            if (font != null)
                text.font = font;
            text.fontSize = size;
            text.color = color;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.raycastTarget = false;
            return text;
        }

        private static string[] BuildDigits()
        {
            var digits = new string[MaxCachedSeconds + 1];
            for (int i = 0; i < digits.Length; i++)
                digits[i] = i.ToString();
            return digits;
        }
    }
}
