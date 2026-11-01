using System.Collections.Generic;
using CQC.Game.Ship;
using CQC.Game.UI.Palette;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Player.ShipIndicators
{
    /// <summary>
    /// Small, quiet arrows in one player's view pointing at every other ship that is outside it, tinted in each ship's
    /// pilot colour, on a ring around the player's own ship. They show only while no other ship is in the view (to help
    /// find the fight) and hide while the player's ship is dead. Nearer ships read stronger
    /// (bigger, more opaque). Every tunable lives on <see cref="ShipIndicatorJuice"/>.
    /// Sits on a full-view RectTransform inside the player's split-screen HUD canvas, so it clips to that view and hides
    /// with the HUD. Arrows are pooled; nothing is allocated per frame once every ship has had an arrow.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class OffscreenShipIndicators : MonoBehaviour
    {
        // The chevron sprite points along +X; rows are listed top to bottom.
        private const int ChevronWidth = 5;
        private const int ChevronHeight = 7;
        private const string Chevron =
            "XX..." +
            ".XX.." +
            "..XX." +
            "...XX" +
            "..XX." +
            ".XX.." +
            "XX...";

        [SerializeField] private ShipIndicatorJuice juice;

        private sealed class Arrow
        {
            public RectTransform Rect;
            public Image Image;
            public ShipOutline Outline;
            public float Shown;
            public bool Seen;
        }

        private readonly Dictionary<ShipMovement, Arrow> m_Arrows = new();
        private readonly Stack<Arrow> m_Free = new();
        private readonly List<ShipMovement> m_Stale = new();

        private IPlayer m_Player;
        private RectTransform m_Rect;
        private Canvas m_Canvas;
        private GameObject m_OwnShipObject;
        private ShipMovement m_OwnShip;
        private Texture2D m_ChevronTexture;
        private Sprite m_Chevron;

        public void AssignToPlayer(IPlayer player)
        {
            m_Player = player;
            m_OwnShipObject = null;
            m_OwnShip = null;
        }

        private void Awake()
        {
            m_Rect = (RectTransform)transform;
            m_Canvas = GetComponentInParent<Canvas>();
            if (juice == null)
                Debug.LogError($"{nameof(OffscreenShipIndicators)} needs a {nameof(ShipIndicatorJuice)}.", this);
        }

        private void OnDisable()
        {
            foreach (var arrow in m_Arrows.Values)
                Release(arrow);
            m_Arrows.Clear();
        }

        private void OnDestroy()
        {
            if (m_Chevron != null)
                Destroy(m_Chevron);
            if (m_ChevronTexture != null)
                Destroy(m_ChevronTexture);
        }

        private void LateUpdate()
        {
            Camera cam = m_Canvas != null ? m_Canvas.worldCamera : null;
            if (juice == null || m_Player == null || cam == null)
            {
                HideAll();
                return;
            }

            RefreshOwnShip();
            bool ownAlive = m_OwnShip != null && m_OwnShip.IsTrackable;

            Vector2 viewSize = m_Rect.rect.size;
            Vector2 halfView = viewSize * 0.5f;
            Vector2 edge = Vector2.Max(Vector2.zero, halfView - Vector2.one * juice.edgeInset);

            Vector3 cameraPoint = cam.transform.position;
            Vector2 pxPerUnitProbe = ToView(cam, cameraPoint + cam.transform.up, viewSize) - ToView(cam, cameraPoint, viewSize);
            float margin = juice.offscreenMargin * pxPerUnitProbe.magnitude;

            Vector2 reference = ownAlive ? (Vector2)m_OwnShip.transform.position : (Vector2)cameraPoint;
            Vector2 ownView = ownAlive ? ToView(cam, m_OwnShip.transform.position, viewSize) : Vector2.zero;
            float dt = Time.unscaledDeltaTime;

            foreach (var arrow in m_Arrows.Values)
                arrow.Seen = false;

            IReadOnlyList<ShipMovement> ships = ShipRegistry.All;
            // Arrows only help find the fight: once any other ship is in view, they all fade out.
            bool alone = true;
            for (int i = 0; i < ships.Count && alone; i++)
            {
                ShipMovement ship = ships[i];
                if (ship != null && ship != m_OwnShip && ship.isActiveAndEnabled && ship.IsTrackable
                    && ShipIndicatorLayout.IsInside(ToView(cam, ship.transform.position, viewSize), halfView))
                    alone = false;
            }

            for (int i = 0; i < ships.Count; i++)
            {
                ShipMovement ship = ships[i];
                if (ship == null || ship == m_OwnShip || !ship.isActiveAndEnabled)
                    continue;

                if (!m_Arrows.TryGetValue(ship, out Arrow arrow))
                {
                    arrow = Claim(ship);
                    m_Arrows.Add(ship, arrow);
                }

                arrow.Seen = true;
                Vector3 world = ship.transform.position;
                Vector2 target = ToView(cam, world, viewSize);
                bool want = ship.IsTrackable
                            && !ShipIndicatorLayout.IsInside(target, halfView + Vector2.one * margin)
                            && ownAlive
                            && alone;

                arrow.Shown = Mathf.MoveTowards(arrow.Shown, want ? 1f : 0f, dt / (want ? juice.fadeInTime : juice.fadeOutTime));
                if (arrow.Shown <= 0f)
                {
                    arrow.Image.enabled = false;
                    continue;
                }

                Vector2 point = ShipIndicatorLayout.AroundShip(ownView, target, juice.ringRadius, edge, out float angle);

                float distance = Vector2.Distance(reference, world);
                float strength = 1f - Mathf.InverseLerp(juice.nearDistance, juice.farDistance, distance);
                float scale = Mathf.Lerp(juice.farScale, 1f, strength);
                // OutCubic while appearing, InCubic while leaving.
                float s = arrow.Shown;
                float fade = want ? 1f - (1f - s) * (1f - s) * (1f - s) : s * s * s;

                Color colour = arrow.Outline != null ? arrow.Outline.Colour : Superficial35Palette.Text;
                // Light swatches (yellow) read far brighter than red or blue at the same alpha; fade them down to match.
                float evenOut = Mathf.Min(1f, juice.brightnessCap / Mathf.Max(0.01f, colour.grayscale));
                colour.a = Mathf.Lerp(juice.farAlpha, juice.nearAlpha, strength) * fade * evenOut;

                float height = juice.arrowSize * scale;
                arrow.Rect.sizeDelta = new Vector2(height * ChevronWidth / ChevronHeight, height);
                arrow.Rect.anchoredPosition = point;
                arrow.Rect.localRotation = Quaternion.Euler(0f, 0f, angle);
                arrow.Image.color = colour;
                arrow.Image.enabled = true;
            }

            ReleaseUnseen();
        }

        // The point in view-local units (origin at the view centre) where the camera sees world position.
        private static Vector2 ToView(Camera cam, Vector3 world, Vector2 viewSize)
        {
            Vector3 viewport = cam.WorldToViewportPoint(world);
            return new Vector2((viewport.x - 0.5f) * viewSize.x, (viewport.y - 0.5f) * viewSize.y);
        }

        private void RefreshOwnShip()
        {
            GameObject spawned = m_Player.SpawnedShip;
            if (spawned == m_OwnShipObject && (m_OwnShip != null || spawned == null))
                return;
            m_OwnShipObject = spawned;
            m_OwnShip = spawned != null ? spawned.GetComponentInChildren<ShipMovement>(true) : null;
        }

        private void ReleaseUnseen()
        {
            foreach (var pair in m_Arrows)
            {
                if (!pair.Value.Seen)
                    m_Stale.Add(pair.Key);
            }

            foreach (var ship in m_Stale)
            {
                Release(m_Arrows[ship]);
                m_Arrows.Remove(ship);
            }

            m_Stale.Clear();
        }

        private void HideAll()
        {
            if (m_Arrows.Count == 0)
                return;
            foreach (var arrow in m_Arrows.Values)
                Release(arrow);
            m_Arrows.Clear();
        }

        private Arrow Claim(ShipMovement ship)
        {
            Arrow arrow = m_Free.Count > 0 ? m_Free.Pop() : Build();
            arrow.Outline = ship.GetComponentInChildren<ShipOutline>(true);
            arrow.Shown = 0f;
            arrow.Image.enabled = false;
            return arrow;
        }

        private void Release(Arrow arrow)
        {
            arrow.Outline = null;
            arrow.Shown = 0f;
            if (arrow.Image != null)
                arrow.Image.enabled = false;
            m_Free.Push(arrow);
        }

        private Arrow Build()
        {
            EnsureChevron();
            var go = new GameObject("Ship Arrow", typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(m_Rect, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);

            var image = go.AddComponent<Image>();
            image.sprite = m_Chevron;
            image.raycastTarget = false;
            image.enabled = false;
            return new Arrow { Rect = rect, Image = image };
        }

        private void EnsureChevron()
        {
            if (m_Chevron != null)
                return;

            const int width = ChevronWidth;
            const int height = ChevronHeight;
            m_ChevronTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = "Ship Arrow Chevron",
            };

            var clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = 0; x < width; x++)
                    m_ChevronTexture.SetPixel(x, y, Chevron[row + x] == 'X' ? Color.white : clear);
            }

            m_ChevronTexture.Apply();
            m_Chevron = Sprite.Create(m_ChevronTexture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f), 1f);
        }
    }
}
