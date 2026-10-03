using CQC.Game.Animation;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.GameModeSelect
{
    /// <summary>Plays a SpriteAnimation on a UI Image (game mode explainer banners). Uses unscaled time.</summary>
    [RequireComponent(typeof(Image))]
    public class SpriteFlipbook : MonoBehaviour
    {
        [SerializeField] private SpriteAnimation spriteAnimation;
        [SerializeField, Tooltip("Crossfade each frame into the next instead of hard cutting.")] private bool interpolate;

        private Image m_Image;
        private Image m_Blend;
        private float m_Time;

        /// <summary>Swaps the animation at runtime, e.g. when a different game mode is highlighted.</summary>
        public void SetAnimation(SpriteAnimation newAnimation)
        {
            spriteAnimation = newAnimation;
            m_Time = 0f;
            if (m_Image == null)
                m_Image = GetComponent<Image>();   // may be called before Awake
            m_Image.enabled = spriteAnimation != null && spriteAnimation.FrameCount > 0;
            Apply();
        }

        private void Awake()
        {
            m_Image = GetComponent<Image>();
            if (!interpolate)
                return;

            // Overlay child that fades the next frame in over the current one.
            var go = new GameObject("Blend", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.offsetMin = rect.offsetMax = Vector2.zero;
            m_Blend = go.GetComponent<Image>();
            m_Blend.raycastTarget = false;
            m_Blend.preserveAspect = m_Image.preserveAspect;
        }

        private void OnEnable()
        {
            m_Time = 0f;
            Apply();
        }

        private void Update()
        {
            m_Time += Time.unscaledDeltaTime;
            Apply();
        }

        private void Apply()
        {
            if (spriteAnimation == null || spriteAnimation.FrameCount == 0)
                return;
            var index = spriteAnimation.GetFrameIndex(m_Time);
            var frame = spriteAnimation.Frames[index];
            if (m_Image.sprite != frame)
                m_Image.sprite = frame;

            if (m_Blend == null)
                return;
            var position = m_Time * spriteAnimation.FramesPerSecond;
            m_Blend.sprite = spriteAnimation.Frames[(index + 1) % spriteAnimation.FrameCount];
            var color = m_Image.color;
            color.a *= position - Mathf.Floor(position);
            m_Blend.color = color;
        }
    }
}
