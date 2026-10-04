using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

namespace CQC.Game.Menu.MapSelect
{
    /// <summary>
    /// Preview of the shown map. Two layers swap roles so the new preview fades in over the old one, drifting in from
    /// the side the player navigated toward. A null preview fades to nothing, showing what is behind. An optional clip
    /// plays on top once it has started, so the image shows until the first video frame is ready.
    /// </summary>
    [AddComponentMenu("CQC/Menu/Map Backdrop")]
    public sealed class MapBackdrop : MonoBehaviour
    {
        [Serializable]
        private sealed class Layer
        {
            [Tooltip("Stretched to the screen; this is what drifts.")] public RectTransform root;
            [Tooltip("Child of the root with an AspectRatioFitter set to Envelope Parent.")] public Image image;
            [NonSerialized] public CanvasGroup group;
            [NonSerialized] public AspectRatioFitter fitter;
            [NonSerialized] public Vector2 home;
        }

        [SerializeField] private Layer layerA = new();
        [SerializeField] private Layer layerB = new();

        [Header("Video")]
        [SerializeField, Tooltip("Optional. Plays a map's preview clip into the video image.")] private VideoPlayer videoPlayer;
        [SerializeField, Tooltip("Shows the clip above the image layers; hidden while no clip is playing.")] private RawImage videoImage;

        [Header("Transition")]
        [SerializeField] private float driftOffset = 40f;
        [SerializeField, Min(0f)] private float slideDuration = 0.45f;
        [SerializeField, Min(0f), Tooltip("Used when only the preview changes, e.g. a different variant.")]
        private float crossfadeDuration = 0.25f;
        [SerializeField] private Ease ease = Ease.OutCubic;

        private Layer m_Front;
        private Layer m_Back;
        private Sequence m_Transition;
        private RenderTexture m_VideoTexture;

        private void Awake()
        {
            Init(layerA);
            Init(layerB);
            m_Front = layerA;
            m_Back = layerB;
            m_Front.group.alpha = 0f;
            m_Back.group.alpha = 0f;
            if (videoImage != null)
                videoImage.enabled = false;
            if (videoPlayer != null) {
                videoPlayer.playOnAwake = false;
                videoPlayer.isLooping = true;
                videoPlayer.audioOutputMode = VideoAudioOutputMode.None;
                videoPlayer.renderMode = VideoRenderMode.RenderTexture;
                videoPlayer.started += OnVideoStarted;
            }
        }

        private void OnDisable()
        {
            Settle();
            if (videoPlayer != null)
                videoPlayer.Stop();
            if (videoImage != null)
                videoImage.enabled = false;
        }

        private void OnDestroy()
        {
            if (videoPlayer != null)
                videoPlayer.started -= OnVideoStarted;
            if (m_VideoTexture != null) {
                m_VideoTexture.Release();
                Destroy(m_VideoTexture);
            }
        }

        /// <summary>Plays <paramref name="clip"/> over the image, or stops video when null.</summary>
        public void ShowVideo(VideoClip clip)
        {
            if (videoPlayer == null || videoImage == null)
                return;
            if (clip == videoPlayer.clip && videoPlayer.isPlaying)
                return;
            videoImage.enabled = false;
            videoPlayer.Stop();
            videoPlayer.clip = clip;
            if (clip == null)
                return;
            int width = Mathf.Max(1, (int)clip.width), height = Mathf.Max(1, (int)clip.height);
            if (m_VideoTexture == null || m_VideoTexture.width != width || m_VideoTexture.height != height) {
                if (m_VideoTexture != null) {
                    m_VideoTexture.Release();
                    Destroy(m_VideoTexture);
                }
                // Point filtered so pixel-art footage stays crisp when scaled up.
                m_VideoTexture = new RenderTexture(width, height, 0) { filterMode = FilterMode.Point, name = "Map Preview Video" };
            }
            videoPlayer.targetTexture = m_VideoTexture;
            videoImage.texture = m_VideoTexture;
            videoPlayer.Play();
        }

        private void OnVideoStarted(VideoPlayer _)
        {
            if (videoImage != null)
                videoImage.enabled = true;
        }

        /// <summary>
        /// Shows <paramref name="preview"/>. <paramref name="direction"/> is -1/+1 to drift in from that side,
        /// 0 to crossfade in place; <paramref name="animate"/> false snaps.
        /// </summary>
        public void Show(Sprite preview, int direction, bool animate)
        {
            Settle();
            float targetAlpha = preview != null ? 1f : 0f;
            if (!animate) {
                Apply(m_Front, preview);
                m_Front.group.alpha = targetAlpha;
                return;
            }

            var incoming = m_Back;
            var outgoing = m_Front;
            m_Front = incoming;
            m_Back = outgoing;

            Apply(incoming, preview);
            // Above the outgoing layer but still under any shading siblings placed after both layers.
            int top = Mathf.Max(incoming.root.GetSiblingIndex(), outgoing.root.GetSiblingIndex());
            incoming.root.SetSiblingIndex(top);
            Vector2 offset = new Vector2(direction * driftOffset, 0f);
            incoming.root.anchoredPosition = incoming.home + offset;
            incoming.group.alpha = 0f;

            float duration = direction == 0 ? crossfadeDuration : slideDuration;
            m_Transition = DOTween.Sequence().SetUpdate(true).SetLink(gameObject);
            m_Transition.Insert(0f, incoming.group.DOFade(targetAlpha, duration).SetEase(ease));
            m_Transition.Insert(0f, incoming.root.DOAnchorPos(incoming.home, duration).SetEase(ease));
            m_Transition.Insert(0f, outgoing.group.DOFade(0f, duration).SetEase(ease));
            m_Transition.Insert(0f, outgoing.root.DOAnchorPos(outgoing.home - offset, duration).SetEase(ease));
        }

        // Finishes any running fade instantly so a new one starts from rest.
        private void Settle()
        {
            if (m_Transition == null)
                return;
            m_Transition.Complete();
            m_Transition = null;
            m_Back.group.alpha = 0f;
            m_Back.root.anchoredPosition = m_Back.home;
            m_Front.root.anchoredPosition = m_Front.home;
        }

        private static void Apply(Layer layer, Sprite sprite)
        {
            if (layer.image == null)
                return;
            layer.image.sprite = sprite;
            layer.image.enabled = sprite != null;
            if (sprite != null && layer.fitter != null && sprite.rect.height > 0f)
                layer.fitter.aspectRatio = sprite.rect.width / sprite.rect.height;
        }

        private static void Init(Layer layer)
        {
            layer.group = layer.root.TryGetComponent(out CanvasGroup group) ? group : layer.root.gameObject.AddComponent<CanvasGroup>();
            layer.group.blocksRaycasts = false;
            layer.home = layer.root.anchoredPosition;
            if (layer.image != null)
                layer.image.TryGetComponent(out layer.fitter);
        }
    }
}
