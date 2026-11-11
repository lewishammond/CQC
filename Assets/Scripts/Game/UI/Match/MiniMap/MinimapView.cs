using System.Collections.Generic;
using CQC.Game.Arena;
using CQC.Game.Props;
using CQC.Game.Props.CTF;
using CQC.Game.Props.Hill;
using CQC.Game.PowerUps;
using CQC.Game.Match;
using CQC.Game.Ship;
using CQC.Game.Splitscreen;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
using CQC.Settings;
using Game.Player;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.UI.Match.Minimap
{
    /// <summary>
    /// The shared match minimap: the arena disc with solid props, King of the Hill zones, flag bases, flags and
    /// ships (player colour, pointing where they face). One Screen Space Overlay canvas for the whole screen, built
    /// in code from <see cref="MinimapJuice"/>. Placement follows <see cref="MinimapLayout"/>: bottom-right for one
    /// player, centre for two and four, the empty view for three (or centre with the
    /// <see cref="GameSettings.MinimapCentreThreePlayers"/> setting). Lives under the Split Screen Camera Controller.
    /// </summary>
    public sealed class MinimapView : MonoBehaviour
    {
        private const float ReferenceHeight = 1080f;

        private const int ShipWidth = 7;
        private const int ShipHeight = 7;
        private const string ShipPixels =
            "...X..." +
            "..XXX.." +
            "..XXX.." +
            ".XXXXX." +
            ".XXXXX." +
            "XXX.XXX" +
            "XX...XX";

        private const int FlagWidth = 7;
        private const int FlagHeight = 8;
        private const string FlagPixels =
            "XX....." +
            "XXXXX.." +
            "XXXXXXX" +
            "XXXXX.." +
            "XX....." +
            "XX....." +
            "XX....." +
            "XX.....";

        [SerializeField] private MinimapJuice juice;

        private const int PowerUpWidth = 7;
        private const int PowerUpHeight = 7;
        private const string PowerUpPixels =
            "...X..." +
            "..XXX.." +
            ".XXXXX." +
            "XXXXXXX" +
            ".XXXXX." +
            "..XXX.." +
            "...X...";

        private struct Rock
        {
            public Transform Transform;
            public float WorldDiameter;
            public bool InRegion;
        }

        private struct StationPiece
        {
            public Transform Transform;
            public Vector2 WorldSize;
        }

        private readonly List<Rock> m_Rocks = new();
        private readonly List<StationPiece> m_Stations = new();
        private readonly List<int> m_Parent = new();
        private readonly List<int> m_GroupSize = new();
        private readonly List<Image> m_RockImages = new();
        private readonly List<Image> m_StationImages = new();
        private readonly List<Image> m_PowerUpImages = new();
        private readonly List<Image> m_HillImages = new();
        private readonly List<Image> m_BaseImages = new();
        private readonly List<Image> m_FlagImages = new();
        private readonly List<Image> m_ShipImages = new();
        private readonly List<Texture2D> m_Textures = new();

        private SplitscreenController m_Controller;
        private ArenaBounds m_Arena;
        private Canvas m_Canvas;
        private CanvasGroup m_Group;
        private RectTransform m_CanvasRect;
        private RectTransform m_Map;
        private RectTransform m_RockLayer, m_StationLayer, m_HillLayer, m_PowerUpLayer, m_BaseLayer,
            m_FlagLayer, m_ShipLayer;
        private Sprite m_Disc, m_Ring, m_Square, m_Ship, m_Flag, m_PowerUp;
        private bool m_CentreThreePlayers;
        private bool m_LayoutDirty = true;
        private Vector2 m_LastCanvasSize;
        private float m_NextScan;
        private float m_Shown;
        private float m_HudOpacity = 1f;
        private Texture2D m_RegionTexture;
        private RawImage m_RegionImage;
        private float[] m_Field;
        private Color32[] m_RegionPixels;

        private void Awake()
        {
            if (juice == null)
            {
                Debug.LogError("MinimapView needs a MinimapJuice asset.", this);
                enabled = false;
                return;
            }
            Build();
        }

        private void OnEnable()
        {
            m_Controller = GetComponentInParent<SplitscreenController>();
            if (m_Controller != null)
                m_Controller.ViewsChanged += MarkLayoutDirty;
            GameSettingsHub.Subscribe(ApplySettings);
            m_LayoutDirty = true;
            m_NextScan = 0f;
        }

        private void OnDisable()
        {
            if (m_Controller != null)
                m_Controller.ViewsChanged -= MarkLayoutDirty;
            GameSettingsHub.Unsubscribe(ApplySettings);
        }

        private void OnDestroy()
        {
            for (int i = 0; i < m_Textures.Count; i++)
                Destroy(m_Textures[i]);
            Destroy(m_Disc);
            Destroy(m_Ring);
            Destroy(m_Ship);
            Destroy(m_Flag);
            Destroy(m_Square);
            Destroy(m_PowerUp);
            Destroy(m_RegionTexture);
            if (m_Canvas != null)
                Destroy(m_Canvas.gameObject);
        }

        private void ApplySettings(GameSettings settings)
        {
            m_CentreThreePlayers = settings.MinimapCentreThreePlayers;
            m_HudOpacity = Mathf.Clamp01(settings.HudOpacity);
            m_LayoutDirty = true;
        }

        private void MarkLayoutDirty() => m_LayoutDirty = true;

        private void LateUpdate()
        {
            if (m_Canvas == null)
                return;

            if (Time.unscaledTime >= m_NextScan)
            {
                m_NextScan = Time.unscaledTime + Mathf.Max(0.25f, juice.rescanSeconds);
                if (m_Arena == null)
                    m_Arena = FindAnyObjectByType<ArenaBounds>();
                if (m_Arena != null)
                    ScanProps();
            }

            // Only while a match is in play: hidden through loading, the intro card and the results screen.
            int playerCount = m_Controller != null ? m_Controller.PlayerCount : 0;
            bool wanted = m_Arena != null && MatchRunner.TryGetInstance(out MatchRunner runner) && runner.IsRunning
                && MinimapLayout.PlacementFor(playerCount, m_CentreThreePlayers) != MinimapPlacement.Hidden;
            float fadeSeconds = wanted ? juice.fadeInSeconds : juice.fadeOutSeconds;
            m_Shown = Mathf.MoveTowards(m_Shown, wanted ? 1f : 0f,
                fadeSeconds > 0f ? Time.unscaledDeltaTime / fadeSeconds : 1f);
            m_Group.alpha = m_Shown * m_HudOpacity;
            bool visible = m_Shown > 0f;
            if (m_Map.gameObject.activeSelf != visible)
                m_Map.gameObject.SetActive(visible);
            if (!visible)
                return;

            Vector2 canvasSize = m_CanvasRect.rect.size;
            if (m_LayoutDirty || canvasSize != m_LastCanvasSize)
            {
                ApplyLayout(playerCount, canvasSize);
                m_LastCanvasSize = canvasSize;
                m_LayoutDirty = false;
            }

            float radius = m_Map.rect.width * 0.5f * (1f - juice.rimWidth);
            Vector2 centre = m_Arena.Center;
            float arenaRadius = m_Arena.Radius;

            // The baked region picture spans the arena's bounding square.
            m_RegionImage.rectTransform.sizeDelta = Vector2.one * (2f * radius);
            m_RegionImage.enabled = m_RegionTexture != null;

            DrawRocks(centre, arenaRadius, radius);
            DrawStations(centre, arenaRadius, radius);
            DrawHills(centre, arenaRadius, radius);
            DrawPowerUps(centre, arenaRadius, radius);
            DrawFlags(centre, arenaRadius, radius);
            DrawShips(centre, arenaRadius, radius);
        }

        // ---- Layout -------------------------------------------------------------------------------------------------

        private void ApplyLayout(int playerCount, Vector2 canvasSize)
        {
            switch (MinimapLayout.PlacementFor(playerCount, m_CentreThreePlayers))
            {
                case MinimapPlacement.Corner:
                    m_Map.anchorMin = m_Map.anchorMax = m_Map.pivot = new Vector2(1f, 0f);
                    m_Map.sizeDelta = Vector2.one * juice.cornerSize;
                    m_Map.anchoredPosition = new Vector2(-juice.cornerMargin, juice.cornerMargin);
                    break;
                case MinimapPlacement.EmptySlot:
                    SplitscreenController.TryGetEmptySlotViewport(playerCount, out Rect slot);
                    float side = Mathf.Min(slot.width * canvasSize.x, slot.height * canvasSize.y) * juice.emptySlotFill;
                    m_Map.anchorMin = m_Map.anchorMax = slot.center;
                    m_Map.pivot = Vector2.one * 0.5f;
                    m_Map.sizeDelta = Vector2.one * side;
                    m_Map.anchoredPosition = Vector2.zero;
                    break;
                default:
                    m_Map.anchorMin = m_Map.anchorMax = m_Map.pivot = Vector2.one * 0.5f;
                    m_Map.sizeDelta = Vector2.one * juice.centreSize;
                    m_Map.anchoredPosition = Vector2.zero;
                    break;
            }
        }

        // ---- Drawing ------------------------------------------------------------------------------------------------

        private void ScanProps()
        {
            m_Rocks.Clear();
            m_Stations.Clear();
            var props = FindObjectsByType<LevelProp>(FindObjectsInactive.Exclude);
            for (int i = 0; i < props.Length; i++)
            {
                LevelProp prop = props[i];
                if (!prop.Behaviour.IsSolid)
                    continue;
                switch (prop.Category)
                {
                    case PropCategory.Asteroid:
                        m_Rocks.Add(new Rock { Transform = prop.transform, WorldDiameter = AreaDiameter(SpriteSize(prop)) });
                        break;
                    case PropCategory.Station:
                    case PropCategory.StationLayout:
                        m_Stations.Add(new StationPiece { Transform = prop.transform, WorldSize = SpriteSize(prop) });
                        break;
                }
            }
            GroupRocksIntoRegions();
            BakeRegions();
        }

        /// <summary>
        /// Single-linkage grouping: rocks whose edges are within <see cref="MinimapJuice.regionLinkGapShips"/> join a
        /// group, and groups of <see cref="MinimapJuice.regionMinRocks"/> or more are drawn as a region.
        /// </summary>
        private void GroupRocksIntoRegions()
        {
            int count = m_Rocks.Count;
            m_Parent.Clear();
            m_GroupSize.Clear();
            for (int i = 0; i < count; i++)
            {
                m_Parent.Add(i);
                m_GroupSize.Add(1);
            }

            float gap = PropUnits.ShipsToUnits(juice.regionLinkGapShips);
            for (int i = 0; i < count; i++)
            {
                Vector2 a = m_Rocks[i].Transform.position;
                float ra = m_Rocks[i].WorldDiameter * 0.5f;
                for (int j = i + 1; j < count; j++)
                {
                    float reach = ra + m_Rocks[j].WorldDiameter * 0.5f + gap;
                    if (((Vector2)m_Rocks[j].Transform.position - a).sqrMagnitude <= reach * reach)
                        Union(i, j);
                }
            }

            for (int i = 0; i < count; i++)
            {
                Rock rock = m_Rocks[i];
                rock.InRegion = m_GroupSize[Find(i)] >= juice.regionMinRocks;
                m_Rocks[i] = rock;
            }
        }

        private int Find(int i)
        {
            while (m_Parent[i] != i)
            {
                m_Parent[i] = m_Parent[m_Parent[i]];
                i = m_Parent[i];
            }
            return i;
        }

        private void Union(int a, int b)
        {
            a = Find(a);
            b = Find(b);
            if (a == b)
                return;
            if (m_GroupSize[a] < m_GroupSize[b])
                (a, b) = (b, a);
            m_Parent[b] = a;
            m_GroupSize[a] += m_GroupSize[b];
        }

        /// <summary>The prop's sprite size in world units, unrotated (so spinning rocks don't grow).</summary>
        private static Vector2 SpriteSize(LevelProp prop)
        {
            Sprite sprite = prop.Sprite;
            if (sprite == null)
                return Vector2.zero;
            Vector3 scale = prop.transform.lossyScale;
            return Vector2.Scale(sprite.bounds.size, new Vector2(Mathf.Abs(scale.x), Mathf.Abs(scale.y)));
        }

        /// <summary>The diameter of a disc with the same area as <paramref name="size"/>.</summary>
        private static float AreaDiameter(Vector2 size) => 2f * Mathf.Sqrt(size.x * size.y / Mathf.PI);

        private void DrawRocks(Vector2 centre, float arenaRadius, float radius)
        {
            Color rockColour = Swatch(juice.rockColour, 1f);
            float minRock = PropUnits.ShipsToUnits(juice.rockMinShips);
            float toMap = radius / arenaRadius;
            int rocks = 0;
            for (int i = 0; i < m_Rocks.Count; i++)
            {
                Rock rock = m_Rocks[i];
                if (rock.InRegion || rock.WorldDiameter < minRock)
                    continue;
                if (rock.Transform == null || !rock.Transform.gameObject.activeInHierarchy)
                    continue;
                Place(Take(m_RockImages, m_RockLayer, m_Disc, ref rocks), rock.Transform.position, centre, arenaRadius,
                    radius, Mathf.Max(juice.rockMinSize, rock.WorldDiameter * toMap), 0f, rockColour);
            }
            HideRest(m_RockImages, rocks);
        }

        /// <summary>
        /// Bakes every region rock into one smooth shape: each rock adds a soft bump to a field, and the field above a
        /// threshold is the region, with a thin edge line. Rebuilt on each prop scan, not every frame.
        /// </summary>
        private void BakeRegions()
        {
            int size = Mathf.Clamp(juice.regionTextureSize, 32, 512);
            if (m_RegionTexture == null || m_RegionTexture.width != size)
            {
                if (m_RegionTexture != null)
                    Destroy(m_RegionTexture);
                m_RegionTexture = new Texture2D(size, size, TextureFormat.RGBA32, false) {
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Bilinear,
                };
                m_RegionImage.texture = m_RegionTexture;
                m_Field = new float[size * size];
                m_RegionPixels = new Color32[size * size];
            }
            System.Array.Clear(m_Field, 0, m_Field.Length);

            // A lone bump of (1 - q)^2 crosses the 0.5 threshold at q ≈ 0.29, i.e. at 0.54 of its reach.
            const float threshold = 0.5f;
            const float reachPerRadius = 1f / 0.54f;
            Vector2 arenaCentre = m_Arena.Center;
            float arenaRadius = m_Arena.Radius;
            float pixelsPerUnit = size * 0.5f / arenaRadius;
            float padding = PropUnits.ShipsToUnits(juice.regionPaddingShips);
            for (int i = 0; i < m_Rocks.Count; i++)
            {
                Rock rock = m_Rocks[i];
                if (!rock.InRegion || rock.Transform == null)
                    continue;
                Vector2 p = ((Vector2)rock.Transform.position - arenaCentre) * pixelsPerUnit + Vector2.one * (size * 0.5f);
                float reach = (rock.WorldDiameter * 0.5f + padding) * reachPerRadius * pixelsPerUnit;
                float reachSq = reach * reach;
                int x0 = Mathf.Max(0, Mathf.FloorToInt(p.x - reach)), x1 = Mathf.Min(size - 1, Mathf.CeilToInt(p.x + reach));
                int y0 = Mathf.Max(0, Mathf.FloorToInt(p.y - reach)), y1 = Mathf.Min(size - 1, Mathf.CeilToInt(p.y + reach));
                for (int y = y0; y <= y1; y++)
                {
                    float dy = y + 0.5f - p.y;
                    for (int x = x0; x <= x1; x++)
                    {
                        float dx = x + 0.5f - p.x;
                        float q = (dx * dx + dy * dy) / reachSq;
                        if (q < 1f)
                            m_Field[y * size + x] += (1f - q) * (1f - q);
                    }
                }
            }

            Color fill = Swatch(juice.regionColour, juice.regionAlpha);
            Color edge = Swatch(juice.regionEdgeColour, 1f);
            float edgeTop = threshold + juice.regionEdgeWidth;
            const float soft = 0.04f;
            for (int i = 0; i < m_Field.Length; i++)
            {
                float f = m_Field[i];
                float inside = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(threshold - soft, threshold + soft, f));
                float onEdge = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(edgeTop - soft, edgeTop + soft, f));
                Color c = Color.Lerp(fill, edge, onEdge);
                c.a *= inside;
                m_RegionPixels[i] = c;
            }
            m_RegionTexture.SetPixels32(m_RegionPixels);
            m_RegionTexture.Apply(false);
        }

        private void DrawStations(Vector2 centre, float arenaRadius, float radius)
        {
            Color colour = Swatch(juice.stationColour, 1f);
            float toMap = radius / arenaRadius;
            int used = 0;
            for (int i = 0; i < m_Stations.Count; i++)
            {
                StationPiece piece = m_Stations[i];
                if (piece.Transform == null || !piece.Transform.gameObject.activeInHierarchy)
                    continue;
                Image image = Take(m_StationImages, m_StationLayer, m_Square, ref used);
                Place(image, piece.Transform.position, centre, arenaRadius, radius, 0f, piece.Transform.eulerAngles.z, colour);
                image.rectTransform.sizeDelta = new Vector2(
                    Mathf.Max(juice.stationMinSize, piece.WorldSize.x * toMap),
                    Mathf.Max(juice.stationMinSize, piece.WorldSize.y * toMap));
            }
            HideRest(m_StationImages, used);
        }

        private void DrawPowerUps(Vector2 centre, float arenaRadius, float radius)
        {
            int used = 0;
            var spawners = PowerUpSpawner.All;
            for (int i = 0; i < spawners.Count; i++)
            {
                PowerUpSpawner spawner = spawners[i];
                if (spawner == null || !spawner.isActiveAndEnabled)
                    continue;
                PowerUpEffect effect = spawner.Effect;
                Color colour = Superficial35PaletteUtility.Get(effect != null ? effect.Swatch : juice.powerUpFallbackColour);
                colour.a = spawner.State == PowerUpSpawnerState.Ready ? 1f : juice.powerUpRechargingAlpha;
                Place(Take(m_PowerUpImages, m_PowerUpLayer, m_PowerUp, ref used), spawner.transform.position, centre,
                    arenaRadius, radius, juice.powerUpSize, 0f, colour);
            }
            HideRest(m_PowerUpImages, used);
        }

        private void DrawHills(Vector2 centre, float arenaRadius, float radius)
        {
            Color colour = Swatch(juice.hillColour, juice.hillAlpha);
            int used = 0;
            var hills = HillZone.Active;
            for (int i = 0; i < hills.Count; i++)
            {
                HillZone hill = hills[i];
                if (hill == null)
                    continue;
                float size = 2f * hill.Radius / arenaRadius * radius;
                Place(Take(m_HillImages, m_HillLayer, m_Disc, ref used), hill.Position, centre, arenaRadius, radius, size, 0f, colour);
            }
            HideRest(m_HillImages, used);
        }

        private void DrawFlags(Vector2 centre, float arenaRadius, float radius)
        {
            int bases = 0, flags = 0;
            var all = FlagBase.All;
            float pulse = 0.65f + 0.35f * Mathf.Cos(Time.unscaledTime * juice.flagAwayPulseHz * 2f * Mathf.PI);
            for (int i = 0; i < all.Count; i++)
            {
                FlagBase flagBase = all[i];
                if (flagBase == null)
                    continue;
                Superficial35Swatch team = FlagState.SwatchOf(flagBase.Team);
                Place(Take(m_BaseImages, m_BaseLayer, m_Ring, ref bases), flagBase.Position, centre, arenaRadius, radius,
                    juice.flagBaseSize, 0f, Swatch(team, juice.flagBaseAlpha));

                FlagState flag = flagBase.Flag;
                if (flag == null || !flag.gameObject.activeInHierarchy)
                    continue;
                Place(Take(m_FlagImages, m_FlagLayer, m_Flag, ref flags), flag.transform.position, centre, arenaRadius, radius,
                    juice.flagSize, 0f, Swatch(team, flag.IsHome ? 1f : pulse));
            }
            HideRest(m_BaseImages, bases);
            HideRest(m_FlagImages, flags);
        }

        private void DrawShips(Vector2 centre, float arenaRadius, float radius)
        {
            int used = 0;
            var ships = ShipRegistry.All;
            for (int i = 0; i < ships.Count; i++)
            {
                ShipMovement ship = ships[i];
                if (ship == null)
                    continue;
                Transform t = ship.transform;
                Place(Take(m_ShipImages, m_ShipLayer, m_Ship, ref used), t.position, centre, arenaRadius, radius,
                    juice.shipSize, t.eulerAngles.z, ShipColour(ship));
            }
            HideRest(m_ShipImages, used);
        }

        private Color ShipColour(ShipMovement ship)
        {
            if (m_Controller != null)
            {
                var players = m_Controller.Players;
                for (int i = 0; i < players.Count; i++)
                {
                    IPlayer player = players[i];
                    if (player != null && player.SpawnedShip == ship.gameObject)
                        return player.PlayerColor;
                }
            }
            if (ship.TryGetComponent(out ShipTeam team) && team.Team is TeamId.A or TeamId.B)
                return Superficial35PaletteUtility.Get(FlagState.SwatchOf(team.Team));
            return Superficial35PaletteUtility.Get(juice.unknownShipColour);
        }

        private static void Place(Image image, Vector2 world, Vector2 centre, float arenaRadius, float radius, float size,
            float rotation, Color colour)
        {
            var rect = image.rectTransform;
            rect.anchoredPosition = MinimapLayout.WorldToMap(world, centre, arenaRadius) * radius;
            rect.sizeDelta = new Vector2(size, size);
            rect.localRotation = Quaternion.Euler(0f, 0f, rotation);
            image.color = colour;
        }

        private Image Take(List<Image> pool, RectTransform layer, Sprite sprite, ref int used)
        {
            if (used == pool.Count)
            {
                Image created = CreateImage("Blip", layer, sprite, Color.white);
                if (layer == m_ShipLayer || layer == m_FlagLayer || layer == m_PowerUpLayer)
                {
                    var outline = created.gameObject.AddComponent<Outline>();
                    outline.effectColor = Swatch(juice.blipOutlineColour, 1f);
                    outline.effectDistance = Vector2.one * juice.blipOutlineDistance;
                    outline.useGraphicAlpha = true;
                }
                pool.Add(created);
            }
            Image image = pool[used++];
            if (!image.enabled)
                image.enabled = true;
            return image;
        }

        private static void HideRest(List<Image> pool, int used)
        {
            for (int i = used; i < pool.Count; i++)
            {
                if (pool[i].enabled)
                    pool[i].enabled = false;
            }
        }

        private Color Swatch(Superficial35Swatch swatch, float alpha)
        {
            Color colour = Superficial35PaletteUtility.Get(swatch);
            colour.a = alpha;
            return colour;
        }

        // ---- Build --------------------------------------------------------------------------------------------------

        private void Build()
        {
            m_Disc = CreateRoundSprite(64, 1f);
            m_Ring = CreateRoundSprite(128, juice.rimWidth);
            m_Ship = CreatePixelSprite(ShipPixels, ShipWidth, ShipHeight);
            m_Flag = CreatePixelSprite(FlagPixels, FlagWidth, FlagHeight);
            m_PowerUp = CreatePixelSprite(PowerUpPixels, PowerUpWidth, PowerUpHeight);
            m_Square = CreatePixelSprite("X", 1, 1);

            var canvasObject = new GameObject("Minimap Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler),
                typeof(CanvasGroup));
            canvasObject.transform.SetParent(transform, false);
            m_Canvas = canvasObject.GetComponent<Canvas>();
            m_Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            m_Canvas.sortingOrder = juice.sortingOrder;
            var scaler = canvasObject.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceHeight * 16f / 9f, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            m_Group = canvasObject.GetComponent<CanvasGroup>();
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;
            m_CanvasRect = (RectTransform)canvasObject.transform;

            m_Map = new GameObject("Map", typeof(RectTransform)).GetComponent<RectTransform>();
            m_Map.SetParent(m_CanvasRect, false);

            Stretch(CreateImage("Fill", m_Map, m_Disc, Swatch(juice.fillColour, juice.fillAlpha)).rectTransform);
            m_RegionImage = new GameObject("Rock Regions", typeof(RectTransform), typeof(RawImage)).GetComponent<RawImage>();
            m_RegionImage.rectTransform.SetParent(m_Map, false);
            m_RegionImage.raycastTarget = false;
            m_RegionImage.color = Color.white;
            m_RockLayer = CreateLayer("Rocks");
            m_StationLayer = CreateLayer("Stations");
            m_HillLayer = CreateLayer("Hills");
            m_PowerUpLayer = CreateLayer("Power-ups");
            m_BaseLayer = CreateLayer("Flag Bases");
            m_FlagLayer = CreateLayer("Flags");
            m_ShipLayer = CreateLayer("Ships");
            Stretch(CreateImage("Rim", m_Map, m_Ring, Swatch(juice.frameColour, 1f)).rectTransform);
        }

        private RectTransform CreateLayer(string layerName)
        {
            var layer = new GameObject(layerName, typeof(RectTransform)).GetComponent<RectTransform>();
            layer.SetParent(m_Map, false);
            layer.anchorMin = layer.anchorMax = Vector2.one * 0.5f;
            layer.sizeDelta = Vector2.zero;
            return layer;
        }

        private static Image CreateImage(string imageName, RectTransform parent, Sprite sprite, Color colour)
        {
            var image = new GameObject(imageName, typeof(RectTransform), typeof(Image)).GetComponent<Image>();
            image.rectTransform.SetParent(parent, false);
            image.sprite = sprite;
            image.color = colour;
            image.raycastTarget = false;
            return image;
        }

        private static void Stretch(RectTransform rect)
        {
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
            rect.anchoredPosition = Vector2.zero;
        }

        /// <summary>An anti-aliased white disc (thickness 1) or ring (thickness = share of the radius).</summary>
        private Sprite CreateRoundSprite(int size, float thickness)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            float half = size * 0.5f;
            float inner = half * (1f - Mathf.Clamp01(thickness));
            var pixels = new Color32[size * size];
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half));
                    float outer = Mathf.Clamp01(half - d);
                    float hole = thickness >= 1f ? 1f : Mathf.Clamp01(d - inner);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(255f * outer * hole));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            m_Textures.Add(texture);
            return Sprite.Create(texture, new Rect(0, 0, size, size), Vector2.one * 0.5f);
        }

        /// <summary>A point-filtered sprite from rows listed top to bottom ('X' = lit).</summary>
        private Sprite CreatePixelSprite(string rows, int width, int height)
        {
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false) {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
            };
            var pixels = new Color32[width * height];
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    bool lit = rows[(height - 1 - y) * width + x] == 'X';
                    pixels[y * width + x] = new Color32(255, 255, 255, lit ? (byte)255 : (byte)0);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            m_Textures.Add(texture);
            return Sprite.Create(texture, new Rect(0, 0, width, height), Vector2.one * 0.5f);
        }
    }
}
