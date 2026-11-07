using System.Collections.Generic;
using CQC.Game.UI.Palette;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.MatchIntro
{
    /// <summary>
    /// The intro's lock-on motif in UI: four corner brackets around a rect. They lock in with a small overshoot and a
    /// white flash, kick out and settle on each beat pulse, and fly apart when released. Shared by every screen that uses
    /// the motif; each feeds its own <see cref="BracketStyle"/> from its juice asset.
    /// </summary>
    public sealed class BracketFrame
    {
        private const float ReleaseDistance = 160f;

        private readonly BracketStyle m_Juice;
        private readonly object m_TweenId;
        private readonly RectTransform m_Root;
        private readonly List<RectTransform> m_Brackets = new();
        private readonly List<Vector2> m_Corners = new();
        private readonly List<Image> m_Images = new();
        private Vector2 m_HalfSize;
        private Color m_Color = Superficial35Palette.Primary;

        public BracketFrame(RectTransform parent, string name, Vector2 framedSize, BracketStyle juice, object tweenId)
        {
            m_Juice = juice;
            m_TweenId = tweenId;
            m_Root = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
            m_Root.SetParent(parent, false);
            m_HalfSize = framedSize * 0.5f + Vector2.one * juice.bracketGap;

            float arm = juice.bracketArm;
            float stroke = juice.strokeWeight;
            foreach (var corner in new[] { new Vector2(-1, 1), new Vector2(1, 1), new Vector2(1, -1), new Vector2(-1, -1) })
            {
                var bracket = new GameObject("Bracket", typeof(RectTransform)).GetComponent<RectTransform>();
                bracket.SetParent(m_Root, false);

                // Arms run inwards from the corner point along both edges.
                var horizontal = CreateArm(bracket, new Vector2(arm, stroke));
                horizontal.rectTransform.anchoredPosition = new Vector2(-corner.x * (arm - stroke) * 0.5f, 0f);
                var vertical = CreateArm(bracket, new Vector2(stroke, arm));
                vertical.rectTransform.anchoredPosition = new Vector2(0f, -corner.y * (arm - stroke) * 0.5f);

                m_Brackets.Add(bracket);
                m_Corners.Add(corner);
            }
            SetSpread(juice.bracketLockFrom);
            SetAlpha(0f);
        }

        public RectTransform Root => m_Root;

        /// <summary>Re-frames a rect of <paramref name="framedSize"/> (e.g. a new target), keeping the current spread at rest.</summary>
        public void SetFramedSize(Vector2 framedSize)
        {
            m_HalfSize = framedSize * 0.5f + Vector2.one * m_Juice.bracketGap;
            SetSpread(0f);
        }

        /// <summary>Brackets close in from outside and lock with a small overshoot and a white flash.</summary>
        public Sequence Lock(Color color)
        {
            m_Color = color;
            var j = m_Juice;
            float spread = j.bracketLockFrom;
            SetSpread(spread);
            SetColor(Superficial35Palette.White);

            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, DOTween.To(() => spread, SetSpread, 0f, j.partIn).SetEase(Ease.OutBack, 1.2f));
            seq.Insert(0f, DOTween.To(() => 0f, SetAlpha, 1f, j.partIn * 0.5f));
            seq.Insert(j.partIn * 0.6f, DOTween.To(() => 0f, t => SetColor(Color.Lerp(Superficial35Palette.White, m_Color, t)),
                1f, 0.15f));
            return seq;
        }

        /// <summary>A beat: brackets kick out and settle back, taking on <paramref name="color"/>.</summary>
        public void Pulse(Color color, float strength = 1f)
        {
            m_Color = color;
            SetColor(color);
            float kick = m_Juice.bracketPulse * strength;
            SetSpread(kick);
            DOTween.To(() => kick, SetSpread, 0f, m_Juice.bracketPulseDuration)
                .SetEase(Ease.OutCubic).SetId(m_TweenId).SetUpdate(true);
        }

        /// <summary>Brackets fly apart and fade.</summary>
        public Sequence Release() => Release(ReleaseDistance);

        /// <summary>Brackets fly <paramref name="distance"/> apart and fade.</summary>
        public Sequence Release(float distance)
        {
            var seq = DOTween.Sequence().SetId(m_TweenId).SetUpdate(true);
            seq.Insert(0f, DOTween.To(() => 0f, SetSpread, distance, m_Juice.partIn).SetEase(Ease.OutCubic));
            seq.Insert(0f, DOTween.To(() => 1f, SetAlpha, 0f, m_Juice.partIn).SetEase(Ease.InCubic));
            return seq;
        }

        public void Hide() => SetAlpha(0f);

        private void SetSpread(float spread)
        {
            for (int i = 0; i < m_Brackets.Count; i++)
            {
                var corner = m_Corners[i];
                m_Brackets[i].anchoredPosition = new Vector2(
                    corner.x * (m_HalfSize.x + spread), corner.y * (m_HalfSize.y + spread));
            }
        }

        private void SetColor(Color color)
        {
            foreach (var image in m_Images)
            {
                float alpha = image.color.a;
                color.a = alpha;
                image.color = color;
            }
        }

        private void SetAlpha(float alpha)
        {
            foreach (var image in m_Images)
            {
                var c = image.color;
                c.a = alpha;
                image.color = c;
            }
        }

        private Image CreateArm(Transform parent, Vector2 size)
        {
            var go = new GameObject("Arm", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(parent, false);
            var image = go.GetComponent<Image>();
            image.raycastTarget = false;
            image.color = m_Color;
            image.rectTransform.sizeDelta = size;
            m_Images.Add(image);
            return image;
        }
    }

    /// <summary>Sizes and timings of a <see cref="BracketFrame"/>, in reference pixels and seconds.</summary>
    [System.Serializable]
    public struct BracketStyle
    {
        [Min(1f)] public float strokeWeight;
        [Min(4f)] public float bracketArm;
        [Tooltip("Space between the framed rect and the brackets.")] public float bracketGap;
        [Tooltip("How far outside their rest position the brackets start when locking.")] public float bracketLockFrom;
        [Tooltip("How far a beat pulse kicks the brackets out.")] public float bracketPulse;
        [Min(0.01f)] public float bracketPulseDuration;
        [Min(0.01f), Tooltip("Lock-in and release duration.")] public float partIn;
    }
}
