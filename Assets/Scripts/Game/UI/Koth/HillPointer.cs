using CQC.Game.GameModes;
using CQC.Game.Ship;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using CQC.Game.UI.Player.ShipIndicators;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Koth
{
    /// <summary>
    /// A double chevron in one player's view pointing at the current hill whenever it is off-screen, on a ring around
    /// the player's ship (the same layout as the ship arrows, but always shown: the hill is the objective). Neutral colour
    /// while empty, the holder's colour while held, pulsing in the warning colour while contested and grey while
    /// pending. Pings (settles from big) when a new hill is picked. Per-player: goes in King of the Hill's player HUD
    /// prefab and fills that view; built in code from <see cref="KothHudJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class HillPointer : GameModeHudElement
    {
        // The double chevron points along +X; rows are listed top to bottom.
        private const int ArrowWidth = 8;
        private const int ArrowHeight = 7;
        private const string Arrow =
            "XX..XX.." +
            ".XX..XX." +
            "..XX..XX" +
            "...XX..X" +
            "..XX..XX" +
            ".XX..XX." +
            "XX..XX..";

        [SerializeField] private KothHudJuice juice;

        private readonly HillHudTracker m_Hill = new();
        private RectTransform m_Rect;
        private Canvas m_Canvas;
        private RectTransform m_ArrowRect;
        private Image m_Image;
        private Texture2D m_Texture;
        private Sprite m_Sprite;
        private GameObject m_OwnShipObject;
        private ShipMovement m_OwnShip;
        private float m_Shown;
        private float m_PingStart = float.NegativeInfinity;

        protected override void OnObserve(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;
            m_Rect = (RectTransform)transform;
            m_Canvas = GetComponentInParent<Canvas>();
            Build();
            m_Hill.Bind(context.Events);
            m_Hill.Changed += OnHillChanged;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            m_Hill.Changed -= OnHillChanged;
            m_Hill.Unbind();
        }

        protected override void OnDestroy()
        {
            if (m_Sprite != null)
                Destroy(m_Sprite);
            if (m_Texture != null)
                Destroy(m_Texture);
            base.OnDestroy();
        }

        /// <summary>The tracker this pointer follows; the HUD debug scene pushes made-up hill events into it.</summary>
        internal HillHudTracker Hill => m_Hill;

        private void OnHillChanged(HillStatusEvent status)
        {
            if (status.Status == HillStatus.Activated)
                m_PingStart = Time.unscaledTime;
        }

        private void LateUpdate()
        {
            if (m_Image == null)
                return;
            Camera cam = m_Canvas != null ? m_Canvas.worldCamera : null;
            if (juice == null || cam == null || Context?.Viewer == null)
            {
                m_Image.enabled = false;
                return;
            }

            RefreshOwnShip();
            bool ownAlive = m_OwnShip != null && m_OwnShip.IsTrackable;
            Vector2 viewSize = m_Rect.rect.size;
            Vector2 halfView = viewSize * 0.5f;
            Vector2 edge = Vector2.Max(Vector2.zero, halfView - Vector2.one * juice.pointerEdgeInset);

            Vector3 cameraPoint = cam.transform.position;
            float pxPerUnit = (ToView(cam, cameraPoint + cam.transform.up, viewSize) - ToView(cam, cameraPoint, viewSize)).magnitude;
            Vector2 target = ToView(cam, m_Hill.Position, viewSize);
            // The hill counts as on-screen while any of it shows, so the arrow hands over to the ring itself.
            float hillPx = m_Hill.Radius * pxPerUnit;
            bool offscreen = !ShipIndicatorLayout.IsInside(target, halfView + Vector2.one * (juice.pointerOffscreenMargin * pxPerUnit + hillPx));
            bool want = m_Hill.HasHill && offscreen;

            float dt = Time.unscaledDeltaTime;
            m_Shown = Mathf.MoveTowards(m_Shown, want ? 1f : 0f, dt / Mathf.Max(0.01f, juice.pointerFadeTime));
            if (m_Shown <= 0f)
            {
                m_Image.enabled = false;
                return;
            }

            Vector2 from = ownAlive ? ToView(cam, m_OwnShip.transform.position, viewSize) : Vector2.zero;
            Vector2 point = ShipIndicatorLayout.AroundShip(from, target, juice.pointerRingRadius, edge, out float angle);

            float now = Time.unscaledTime;
            float ping = juice.pointerPingTime > 0f ? Mathf.Clamp01((now - m_PingStart) / juice.pointerPingTime) : 1f;
            float scale = Mathf.Lerp(juice.pointerPingScale, 1f, 1f - (1f - ping) * (1f - ping) * (1f - ping));

            float alpha = m_Hill.IsPending ? juice.pointerPendingAlpha : juice.pointerAlpha;
            if (m_Hill.IsPending || m_Hill.IsContested)
                alpha *= 0.65f + 0.35f * Mathf.Cos(now * juice.pointerPulseRate * 2f * Mathf.PI);
            float s = m_Shown;
            float fade = want ? 1f - (1f - s) * (1f - s) * (1f - s) : s * s * s;

            Color colour = CurrentColour();
            colour.a = alpha * fade;

            float height = juice.pointerSize * scale;
            m_ArrowRect.sizeDelta = new Vector2(height * ArrowWidth / ArrowHeight, height);
            m_ArrowRect.anchoredPosition = point;
            m_ArrowRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            m_Image.color = colour;
            m_Image.enabled = true;
        }

        private Color CurrentColour()
        {
            if (m_Hill.IsPending)
                return Superficial35PaletteUtility.Get(juice.pendingColour);
            if (m_Hill.IsContested)
                return Superficial35PaletteUtility.Get(juice.contestedColour);
            if (m_Hill.IsHeld && Context.Events != null && Context.Events.TryGetScorer(m_Hill.HolderShipId, out var holder))
                return holder.DisplayColor;
            return Superficial35PaletteUtility.Get(juice.neutralColour);
        }

        private static Vector2 ToView(Camera cam, Vector3 world, Vector2 viewSize)
        {
            Vector3 viewport = cam.WorldToViewportPoint(world);
            return new Vector2((viewport.x - 0.5f) * viewSize.x, (viewport.y - 0.5f) * viewSize.y);
        }

        private void RefreshOwnShip()
        {
            GameObject spawned = Context.Viewer.SpawnedShip;
            if (spawned == m_OwnShipObject && (m_OwnShip != null || spawned == null))
                return;
            m_OwnShipObject = spawned;
            m_OwnShip = spawned != null ? spawned.GetComponentInChildren<ShipMovement>(true) : null;
        }

        private void Build()
        {
            if (m_Image != null)
                return;
            m_Texture = new Texture2D(ArrowWidth, ArrowHeight, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Hill Arrow",
            };
            var clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < ArrowHeight; y++)
            {
                int row = (ArrowHeight - 1 - y) * ArrowWidth;
                for (int x = 0; x < ArrowWidth; x++)
                    m_Texture.SetPixel(x, y, Arrow[row + x] == 'X' ? Color.white : clear);
            }
            m_Texture.Apply();
            m_Sprite = Sprite.Create(m_Texture, new Rect(0, 0, ArrowWidth, ArrowHeight), new Vector2(0.5f, 0.5f), 1f);

            var go = new GameObject("Hill Arrow", typeof(RectTransform));
            m_ArrowRect = (RectTransform)go.transform;
            m_ArrowRect.SetParent(transform, false);
            m_ArrowRect.anchorMin = m_ArrowRect.anchorMax = new Vector2(0.5f, 0.5f);
            m_ArrowRect.pivot = new Vector2(0.5f, 0.5f);
            m_Image = go.AddComponent<Image>();
            m_Image.sprite = m_Sprite;
            m_Image.raycastTarget = false;
            m_Image.enabled = false;
        }
    }
}
