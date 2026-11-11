using CQC.Game.GameModes;
using CQC.Game.Props.CTF;
using CQC.Game.Ship;
using CQC.Game.Teams;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.Palette;
using CQC.Game.UI.Player.ShipIndicators;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Ctf
{
    /// <summary>
    /// Capture the Flag objective pointers on a ring around the player's ship. Unlike the ship arrows, they show
    /// whenever their target is off-screen, even mid-fight. Each pointer is an upright pixel flag with a double
    /// chevron beyond it that points at the target, in the flag team's colour.
    /// <list type="bullet">
    /// <item>Slot 0: the enemy flag, or the player's home base while the player carries it.</item>
    /// <item>Slot 1: the player's own flag while it is away from home, pulsing.</item>
    /// </list>
    /// Per-player: goes in the CTF player HUD prefab. Built in code from <see cref="FlagPointerJuice"/>.
    /// </summary>
    [RequireComponent(typeof(RectTransform))]
    public sealed class FlagPointer : GameModeHudElement
    {
        // Both sprites list rows top to bottom. The chevron points along +X.
        private const int ArrowWidth = 8;
        private const int ArrowHeight = 7;
        private const string ArrowPixels =
            "XX..XX.." +
            ".XX..XX." +
            "..XX..XX" +
            "...XX..X" +
            "..XX..XX" +
            ".XX..XX." +
            "XX..XX..";

        private const int IconWidth = 7;
        private const int IconHeight = 8;
        private const string IconPixels =
            "XX....." +
            "XXXXX.." +
            "XXXXXXX" +
            "XXXXX.." +
            "XX....." +
            "XX....." +
            "XX....." +
            "XX.....";

        private const int SlotCount = 2;

        [SerializeField] private FlagPointerJuice juice;

        private sealed class Pointer
        {
            public RectTransform Arrow;
            public Image ArrowImage;
            public RectTransform Icon;
            public Image IconImage;
            public TeamId FlagTeam;
            public float Shown;
            public float PingStart = float.NegativeInfinity;
        }

        private readonly Pointer[] m_Pointers = new Pointer[SlotCount];
        private RectTransform m_Rect;
        private Canvas m_Canvas;
        private Texture2D m_ArrowTexture;
        private Texture2D m_IconTexture;
        private Sprite m_ArrowSprite;
        private Sprite m_IconSprite;
        private GameObject m_OwnShipObject;
        private ShipMovement m_OwnShip;

        protected override void OnObserve(GameModeHudContext context)
        {
            gameObject.SetActive(context.IsPerPlayer);
            if (!context.IsPerPlayer)
                return;
            m_Rect = (RectTransform)transform;
            m_Canvas = GetComponentInParent<Canvas>();
            if (juice == null)
                Debug.LogError($"{nameof(FlagPointer)} needs a {nameof(FlagPointerJuice)}.", this);
            Build();
            if (context.Events != null)
                context.Events.FlagStatusChanged += OnFlagStatusChanged;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            if (context.Events != null)
                context.Events.FlagStatusChanged -= OnFlagStatusChanged;
        }

        protected override void OnDestroy()
        {
            if (m_ArrowSprite != null)
                Destroy(m_ArrowSprite);
            if (m_IconSprite != null)
                Destroy(m_IconSprite);
            if (m_ArrowTexture != null)
                Destroy(m_ArrowTexture);
            if (m_IconTexture != null)
                Destroy(m_IconTexture);
            base.OnDestroy();
        }

        private void OnFlagStatusChanged(FlagStatusEvent status)
        {
            float now = Time.unscaledTime;
            foreach (Pointer pointer in m_Pointers)
            {
                if (pointer != null && pointer.FlagTeam == status.FlagTeam)
                    pointer.PingStart = now;
            }
        }

        private void LateUpdate()
        {
            if (m_Pointers[0] == null)
                return;
            Camera cam = m_Canvas != null ? m_Canvas.worldCamera : null;
            if (juice == null || cam == null || Context?.Viewer == null)
            {
                HideAll();
                return;
            }

            RefreshOwnShip();
            bool ownAlive = m_OwnShip != null && m_OwnShip.IsTrackable;
            TeamId myTeam = m_OwnShip != null ? ShipTeam.Of(m_OwnShip.gameObject) : TeamId.None;
            if (!ownAlive || myTeam == TeamId.None)
            {
                Fade(false);
                return;
            }

            FlagBase homeBase = FlagBase.Of(myTeam);
            FlagState ownFlag = homeBase != null ? homeBase.Flag : null;
            FlagState enemyFlag = null;
            foreach (FlagBase flagBase in FlagBase.All)
            {
                if (flagBase.Team != myTeam && flagBase.Team != TeamId.None && flagBase.Flag != null)
                {
                    enemyFlag = flagBase.Flag;
                    break;
                }
            }

            Vector2 viewSize = m_Rect.rect.size;
            Vector2 halfView = viewSize * 0.5f;
            Vector2 edge = Vector2.Max(Vector2.zero, halfView - Vector2.one * juice.edgeInset);
            Vector3 cameraPoint = cam.transform.position;
            float pxPerUnit = (ToView(cam, cameraPoint + cam.transform.up, viewSize) - ToView(cam, cameraPoint, viewSize)).magnitude;
            Vector2 offscreenHalf = halfView + Vector2.one * (juice.offscreenMargin * pxPerUnit);
            Vector2 from = ToView(cam, m_OwnShip.transform.position, viewSize);
            float now = Time.unscaledTime;

            // Slot 0: the enemy flag, or home while carrying it.
            bool carrying = enemyFlag != null && enemyFlag.Phase == FlagPhase.Carried && enemyFlag.Carrier == m_OwnShip;
            bool hasEnemy = enemyFlag != null && enemyFlag.Phase != FlagPhase.Respawning;
            if (carrying && homeBase != null)
                Place(m_Pointers[0], homeBase.Position, myTeam, false, cam, viewSize, offscreenHalf, from, edge, now);
            else if (hasEnemy)
                Place(m_Pointers[0], enemyFlag.transform.position, enemyFlag.DefendingTeam, false, cam, viewSize, offscreenHalf, from, edge, now);
            else
                Place(m_Pointers[0], null, TeamId.None, false, cam, viewSize, offscreenHalf, from, edge, now);

            // Slot 1: the own flag while it is away from home.
            bool ownAway = ownFlag != null && (ownFlag.Phase == FlagPhase.Carried || ownFlag.Phase == FlagPhase.Dropped);
            Place(m_Pointers[1], ownAway ? ownFlag.transform.position : null, myTeam, true, cam, viewSize, offscreenHalf, from, edge, now);
        }

        private void Place(Pointer pointer, Vector3? world, TeamId colourTeam, bool alert, Camera cam, Vector2 viewSize,
                           Vector2 offscreenHalf, Vector2 from, Vector2 edge, float now)
        {
            Vector2 target = world.HasValue ? ToView(cam, world.Value, viewSize) : Vector2.zero;
            bool want = world.HasValue && !ShipIndicatorLayout.IsInside(target, offscreenHalf);
            if (world.HasValue)
                pointer.FlagTeam = colourTeam;

            pointer.Shown = Mathf.MoveTowards(pointer.Shown, want ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, juice.fadeTime));
            if (pointer.Shown <= 0f)
            {
                pointer.ArrowImage.enabled = false;
                pointer.IconImage.enabled = false;
                return;
            }
            if (!world.HasValue)
            {
                // Target vanished: fade out where it was.
                ApplyColour(pointer, want, alert, now);
                return;
            }

            Vector2 point = ShipIndicatorLayout.AroundShip(from, target, juice.ringRadius, edge, out float angle);
            Vector2 back = (from - point).sqrMagnitude > 0.0001f ? (from - point).normalized : Vector2.zero;

            float ping = juice.pingTime > 0f ? Mathf.Clamp01((now - pointer.PingStart) / juice.pingTime) : 1f;
            float scale = Mathf.Lerp(juice.pingScale, 1f, 1f - (1f - ping) * (1f - ping) * (1f - ping));

            float arrowHeight = juice.arrowSize * scale;
            pointer.Arrow.sizeDelta = new Vector2(arrowHeight * ArrowWidth / ArrowHeight, arrowHeight);
            pointer.Arrow.anchoredPosition = point;
            pointer.Arrow.localRotation = Quaternion.Euler(0f, 0f, angle);

            float iconHeight = juice.iconSize * scale;
            pointer.Icon.sizeDelta = new Vector2(iconHeight * IconWidth / IconHeight, iconHeight);
            pointer.Icon.anchoredPosition = point + back * juice.iconOffset;

            ApplyColour(pointer, want, alert, now);
        }

        private void ApplyColour(Pointer pointer, bool want, bool alert, float now)
        {
            Color colour = Superficial35PaletteUtility.Get(FlagState.SwatchOf(pointer.FlagTeam));
            float alpha = juice.alpha;
            if (alert)
                alpha *= 0.6f + 0.4f * Mathf.Cos(now * juice.alertPulseRate * 2f * Mathf.PI);
            float s = pointer.Shown;
            colour.a = alpha * (want ? 1f - (1f - s) * (1f - s) * (1f - s) : s * s * s);
            pointer.ArrowImage.color = colour;
            pointer.IconImage.color = colour;
            pointer.ArrowImage.enabled = true;
            pointer.IconImage.enabled = true;
        }

        private void Fade(bool want)
        {
            float dt = Time.unscaledDeltaTime / Mathf.Max(0.01f, juice.fadeTime);
            foreach (Pointer pointer in m_Pointers)
            {
                pointer.Shown = Mathf.MoveTowards(pointer.Shown, want ? 1f : 0f, dt);
                if (pointer.Shown <= 0f)
                {
                    pointer.ArrowImage.enabled = false;
                    pointer.IconImage.enabled = false;
                    continue;
                }
                Color colour = pointer.ArrowImage.color;
                colour.a = juice.alpha * pointer.Shown * pointer.Shown * pointer.Shown;
                pointer.ArrowImage.color = colour;
                pointer.IconImage.color = colour;
            }
        }

        private void HideAll()
        {
            foreach (Pointer pointer in m_Pointers)
            {
                pointer.Shown = 0f;
                pointer.ArrowImage.enabled = false;
                pointer.IconImage.enabled = false;
            }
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
            if (m_Pointers[0] != null)
                return;
            m_ArrowTexture = MakeTexture(ArrowPixels, ArrowWidth, ArrowHeight, "Flag Pointer Arrow");
            m_IconTexture = MakeTexture(IconPixels, IconWidth, IconHeight, "Flag Pointer Icon");
            m_ArrowSprite = Sprite.Create(m_ArrowTexture, new Rect(0, 0, ArrowWidth, ArrowHeight), new Vector2(0.5f, 0.5f), 1f);
            m_IconSprite = Sprite.Create(m_IconTexture, new Rect(0, 0, IconWidth, IconHeight), new Vector2(0.5f, 0.5f), 1f);

            for (int i = 0; i < SlotCount; i++)
            {
                var pointer = new Pointer();
                pointer.Arrow = MakeImage($"Flag Pointer {i} Arrow", m_ArrowSprite, out pointer.ArrowImage);
                pointer.Icon = MakeImage($"Flag Pointer {i} Icon", m_IconSprite, out pointer.IconImage);
                m_Pointers[i] = pointer;
            }
        }

        private RectTransform MakeImage(string objectName, Sprite sprite, out Image image)
        {
            var go = new GameObject(objectName, typeof(RectTransform));
            var rect = (RectTransform)go.transform;
            rect.SetParent(transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            image = go.AddComponent<Image>();
            image.sprite = sprite;
            image.raycastTarget = false;
            image.enabled = false;
            return rect;
        }

        private static Texture2D MakeTexture(string pixels, int width, int height, string textureName)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = textureName,
            };
            var clear = new Color(1f, 1f, 1f, 0f);
            for (int y = 0; y < height; y++)
            {
                int row = (height - 1 - y) * width;
                for (int x = 0; x < width; x++)
                    texture.SetPixel(x, y, pixels[row + x] == 'X' ? Color.white : clear);
            }
            texture.Apply();
            return texture;
        }
    }
}
