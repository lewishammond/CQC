using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player.Hud
{
    /// <summary>
    /// A row of pips built under a RectTransform from a <see cref="PlayerHudJuice.Row"/>. Call <see cref="Show"/> every
    /// frame with the current value; it lights the pips and adds the juice itself when the lit count changes (pops and
    /// sparks for lost pips, a flash for regained ones). Pips that are mid-animation keep their tweened colour until it ends.
    /// </summary>
    public sealed class PipRow
    {
        private readonly PlayerHudJuice m_Juice;
        private readonly PlayerHudJuice.Row m_Style;
        private readonly RectTransform m_Root;
        private readonly object m_TweenId;
        private readonly float m_GlowScale;

        private readonly Image[] m_Pips;
        private readonly float[] m_LockedUntil;
        private readonly Image[] m_Sparks;
        private int m_NextSpark;
        private int m_ShownLit = -1;
        private bool m_EntrancePending;
        private float m_EntranceDelay;

        // Sparks fly out along these, rotated by pip and spark index so neighbouring pops don't match.
        private readonly Vector2[] m_SparkDirections =
        {
            new(-0.7f, 0.7f), new(0.6f, 0.8f), new(1f, 0.1f), new(-1f, -0.2f), new(0f, 1f), new(0.3f, -1f),
        };

        public PipRow(RectTransform root, PlayerHudJuice juice, PlayerHudJuice.Row style, object tweenId)
        {
            m_Root = root;
            m_Juice = juice;
            m_Style = style;
            m_TweenId = tweenId;
            m_GlowScale = Mathf.Pow(2f, juice.glowStops);

            m_Root.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical, style.pipSize.y);

            m_Pips = new Image[style.count];
            m_LockedUntil = new float[style.count];
            for (int i = 0; i < style.count; i++)
            {
                m_Pips[i] = CreateImage("Pip", style.sprite, style.pipSize);
                m_Pips[i].rectTransform.anchoredPosition = PipCentre(i);
                m_Pips[i].color = style.empty;
            }

            // Sparks after the pips so they draw on top.
            m_Sparks = new Image[juice.sparkPoolSize];
            for (int i = 0; i < m_Sparks.Length; i++)
            {
                m_Sparks[i] = CreateImage("Spark", null, Vector2.one * juice.sparkSize);
                m_Sparks[i].color = Color.clear;
            }
        }

        /// <summary>Lights the row to <paramref name="value01"/> in <paramref name="lit"/>. With <paramref name="juicy"/> off
        /// the count jumps silently, e.g. on spawn.</summary>
        public void Show(float value01, Color lit, bool juicy = true)
        {
            if (m_EntrancePending && IsVisible)
                StartEntrance();

            int count = m_Pips.Length;
            float filled = Mathf.Clamp01(value01) * count;
            int litCount = Mathf.FloorToInt(filled + 0.001f);
            float partial = filled - litCount;

            if (juicy && m_ShownLit >= 0)
            {
                if (litCount < m_ShownLit && m_Style.popOnLoss)
                {
                    // Pop from the right-hand end inwards, like the bar being chewed away.
                    for (int i = m_ShownLit - 1; i >= litCount; i--)
                        Pop(i, (m_ShownLit - 1 - i) * m_Juice.popStagger);
                    Settle(m_Juice.hitSettle);
                }
                else if (litCount > m_ShownLit && m_Style.flashOnGain)
                {
                    for (int i = m_ShownLit; i < litCount; i++)
                        Flash(i, 0f, lit);
                }
            }

            m_ShownLit = litCount;

            Color glowing = Glow(lit);
            Color part = glowing;
            part.a = lit.a * m_Juice.partialAlpha;
            float now = Time.unscaledTime;
            for (int i = 0; i < count; i++)
            {
                if (now < m_LockedUntil[i])
                    continue;
                m_Pips[i].color = i < litCount ? glowing : i == litCount && partial > 0f ? part : m_Style.empty;
            }
        }

        /// <summary>Sweeps a white flash along every pip, ending on <paramref name="lit"/>.</summary>
        public void FlashAll(float stagger, Color lit)
        {
            for (int i = 0; i < m_Pips.Length; i++)
                Flash(i, i * stagger, lit);
        }

        /// <summary>Sweeps a flash in <paramref name="tint"/> along every pip, ending on <paramref name="lit"/>.</summary>
        public void PulseAll(float stagger, Color tint, Color lit)
        {
            for (int i = 0; i < m_Pips.Length; i++)
                Flash(i, i * stagger, lit, tint);
        }

        /// <summary>Scales the row up to <paramref name="scale"/> and lets it settle back.</summary>
        public void Settle(float scale)
        {
            m_Root.DOKill();
            m_Root.localScale = Vector3.one * scale;
            m_Root.DOScale(1f, m_Juice.settleTime).SetEase(Ease.OutCubic).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
        }

        /// <summary>Hides the pips and grows them in left to right after <paramref name="delay"/>, as on spawn. Waits until
        /// the HUD is visible, so it isn't spent while the match intro has the HUD faded out.</summary>
        public void PlayEntrance(float delay)
        {
            m_Root.DOKill();
            m_Root.localScale = Vector3.one;
            for (int i = 0; i < m_Pips.Length; i++)
            {
                Image pip = m_Pips[i];
                pip.DOKill();
                pip.rectTransform.DOKill();
                m_LockedUntil[i] = 0f;
                pip.rectTransform.localScale = new Vector3(1f, 0f, 1f);
            }

            m_EntranceDelay = delay;
            m_EntrancePending = true;
        }

        private void StartEntrance()
        {
            m_EntrancePending = false;
            for (int i = 0; i < m_Pips.Length; i++)
            {
                m_Pips[i].rectTransform.DOScaleY(1f, m_Juice.entranceTime).SetDelay(m_EntranceDelay + i * m_Juice.entrancePipStagger)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
            }
        }

        // Inherited alpha includes every parent CanvasGroup, such as the one the match intro fades the HUD with.
        private bool IsVisible => m_Pips.Length > 0 && m_Pips[0].canvasRenderer.GetInheritedAlpha() > 0.01f;

        private void Pop(int index, float delay)
        {
            Image pip = m_Pips[index];
            RectTransform rect = pip.rectTransform;
            pip.DOKill();
            rect.DOKill();
            m_LockedUntil[index] = Time.unscaledTime + delay + m_Juice.popTime;

            DOTween.Sequence()
                .AppendInterval(delay)
                .AppendCallback(() =>
                {
                    pip.color = Glow(m_Juice.flashColor);
                    rect.localScale = Vector3.one * m_Juice.popScale;
                    ThrowSparks(index);
                })
                .Append(pip.DOColor(m_Style.empty, m_Juice.popTime).SetEase(Ease.InCubic))
                .Join(rect.DOScale(1f, m_Juice.popTime).SetEase(Ease.OutCubic))
                .SetTarget(pip).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
        }

        private void Flash(int index, float delay, Color lit) => Flash(index, delay, lit, m_Juice.flashColor);

        private void Flash(int index, float delay, Color lit, Color from)
        {
            Image pip = m_Pips[index];
            pip.DOKill();
            // A killed Pop leaves the pip mid-scale; restore X/Z. Y is left alone because the entrance tween drives it.
            Vector3 scale = pip.rectTransform.localScale;
            pip.rectTransform.localScale = new Vector3(1f, scale.y > 1f ? 1f : scale.y, 1f);
            m_LockedUntil[index] = Time.unscaledTime + delay + m_Juice.flashTime;

            DOTween.Sequence()
                .AppendInterval(delay)
                .AppendCallback(() => pip.color = Glow(from))
                .Append(pip.DOColor(Glow(lit), m_Juice.flashTime).SetEase(Ease.OutCubic))
                .SetTarget(pip).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
        }

        private void ThrowSparks(int pipIndex)
        {
            Vector2 centre = PipCentre(pipIndex);
            for (int k = 0; k < m_Juice.sparksPerPop; k++)
            {
                Image spark = m_Sparks[m_NextSpark];
                m_NextSpark = (m_NextSpark + 1) % m_Sparks.Length;

                RectTransform rect = spark.rectTransform;
                spark.DOKill();
                rect.DOKill();
                rect.anchoredPosition = centre;
                spark.color = Glow(k % 2 == 0 ? m_Juice.flashColor : m_Style.lit);

                Vector2 direction = m_SparkDirections[(pipIndex + k * 2) % m_SparkDirections.Length];
                rect.DOAnchorPos(centre + direction * m_Juice.sparkDistance, m_Juice.sparkTime)
                    .SetEase(Ease.OutCubic).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
                spark.DOFade(0f, m_Juice.sparkTime)
                    .SetEase(Ease.InCubic).SetUpdate(true).SetId(m_TweenId).SetLink(m_Root.gameObject);
            }
        }

        // Pips sit left to right from the row's left edge, centred vertically.
        private Vector2 PipCentre(int index) => new(index * m_Style.step + m_Style.pipSize.x * 0.5f, 0f);

        private Color Glow(Color colour)
        {
            Color hdr = colour * m_GlowScale;
            hdr.a = colour.a;
            return hdr;
        }

        private Image CreateImage(string name, Sprite sprite, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform), typeof(Image));
            var rect = (RectTransform)go.transform;
            rect.SetParent(m_Root, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = size;

            var image = go.GetComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            return image;
        }
    }
}
