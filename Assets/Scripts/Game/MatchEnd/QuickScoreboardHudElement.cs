using System.Collections.Generic;
using System.Text;
using CQC.Game.Localization;
using CQC.Game.MatchResults;
using CQC.Game.UI.GameModeHud;
using CQC.Game.UI.MatchResults;
using CQC.Game.UI.Palette;
using CQC.Settings;
using Game.Player;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.MatchEnd
{
    /// <summary>
    /// A quick scoreboard shown in one player's split view while they hold their Scoreboard button (D-Pad Up / Tab by
    /// default). Reads the same live, mode-specific scores as the results screen, but plain: a dark plate with one row
    /// per pilot or team, the viewer's row framed. Per-player HUD: spawn it under each player's HUD root.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class QuickScoreboardHudElement : GameModeHudElement
    {
        private const string ActionName = "Player/Scoreboard";

        [SerializeField, Tooltip("Fonts and pixel plate sprites, shared with the results screen.")]
        private MatchResultsJuice juice;
        [SerializeField, Tooltip("The ship's input actions. This board makes its own copy so it works while the ship is gone.")]
        private InputActionAsset actionsTemplate;
        [SerializeField, Min(0.01f), Tooltip("Seconds to fade in or out.")]
        private float fadeSeconds = 0.1f;
        [SerializeField, Tooltip("Panel width in reference pixels.")]
        private float panelWidth = 760f;
        [SerializeField, Tooltip("Height of one score row in reference pixels.")]
        private float rowHeight = 56f;
        [SerializeField, Tooltip("Text size in reference pixels.")]
        private float textSize = 30f;

        private struct Row
        {
            public GameObject Root;
            public Image Frame;
            public Image Strip;
            public TextMeshProUGUI Place, Name, Value;
        }

        private readonly List<Row> m_Rows = new();
        private readonly StringBuilder m_Builder = new();
        private InputActionAsset m_Actions;
        private InputAction m_Action;
        private int m_DeviceCount;
        private CanvasGroup m_Group;
        private RectTransform m_Panel;
        private TextMeshProUGUI m_Title, m_Unit;
        private float m_Alpha;
        private bool m_Dirty;

        protected override void OnObserve(GameModeHudContext context)
        {
            if (!context.IsPerPlayer || juice == null || actionsTemplate == null)
            {
                Debug.LogWarning($"{name}: needs a per-player HUD, a juice asset and the input actions.", this);
                return;
            }
            BuildPanel();
            BindInput(context.Viewer);
            context.Scoreboard.ValueChanged += OnScoreChanged;
        }

        protected override void OnStopObserving(GameModeHudContext context)
        {
            context.Scoreboard.ValueChanged -= OnScoreChanged;
            ReleaseInput();
        }

        private void OnScoreChanged(IScoreable scorer, float total) => m_Dirty = true;

        protected override void OnDestroy()
        {
            ReleaseInput();
            base.OnDestroy();
        }

        private void Update()
        {
            if (!IsObserving || m_Group == null)
                return;

            var user = Context.Viewer.InputUser;
            int deviceCount = user.valid ? user.pairedDevices.Count : 0;
            if (deviceCount != m_DeviceCount)
                BindInput(Context.Viewer);

            // Never while the game is paused: the pause menu uses the same D-Pad for navigation.
            bool want = m_Action != null && m_Action.IsPressed() && Context.Runner.IsRunning && Time.timeScale > 0f;
            float target = want ? 1f : 0f;
            if (want && m_Alpha <= 0f)
                m_Dirty = true;
            m_Alpha = Mathf.MoveTowards(m_Alpha, target, Time.unscaledDeltaTime / fadeSeconds);
            m_Group.alpha = m_Alpha;

            if (m_Alpha > 0f && m_Dirty)
                Rebuild();
        }

        // The board reads its own copy of the actions, limited to this player's devices, so it only answers to them.
        // With no devices an asset listens to everything, so then it stays off.
        private void BindInput(IPlayer viewer)
        {
            ReleaseInput();
            var user = viewer.InputUser;
            var devices = user.valid ? user.pairedDevices : default;
            m_DeviceCount = devices.Count;
            if (devices.Count == 0)
                return;

            m_Actions = Instantiate(actionsTemplate);
            m_Actions.devices = devices;
            var primary = ControlPads.Primary(devices);
            ControlPads.ApplyBindings(m_Actions, ControlProfiles.Resolve(ControlPads.KeyFor(primary)));
            m_Action = m_Actions.FindAction(ActionName);
            m_Action?.Enable();
        }

        private void ReleaseInput()
        {
            m_Action = null;
            if (m_Actions == null)
                return;
            m_Actions.Disable();
            Destroy(m_Actions);
            m_Actions = null;
        }

        private void Rebuild()
        {
            m_Dirty = false;
            if (!MatchRunnerResults.TryCreateReport(Context.Runner, out var report))
                return;

            var result = report.Result;
            m_Title.text = (report.ModeName ?? string.Empty).ToUpperForLocale();
            m_Title.color = report.ThemeColor;
            m_Unit.text = ScoreText.Unit(result.Format);

            while (m_Rows.Count < result.Entries.Count)
                m_Rows.Add(BuildRow());

            int viewerId = Context.Viewer.PlayerID;
            for (int i = 0; i < m_Rows.Count; i++)
            {
                var row = m_Rows[i];
                bool used = i < result.Entries.Count;
                row.Root.SetActive(used);
                if (!used)
                    continue;

                var entry = result.Entries[i];
                row.Place.text = ScoreText.Place(entry.Placement);
                row.Strip.color = entry.Color;
                row.Name.text = NameOf(entry);
                row.Value.text = ScoreText.Format(result.Format, entry.Value, entry.IsOut);
                row.Frame.enabled = IsViewer(entry, viewerId);
            }
        }

        private string NameOf(IMatchResultEntry entry)
        {
            if (!entry.IsTeam || entry.Pilots.Count == 0)
                return entry.Name;
            m_Builder.Clear().Append(entry.Name).Append("  <size=70%><color=#").Append(ColorUtility.ToHtmlStringRGB(Superficial35Palette.TextMuted)).Append('>');
            for (int i = 0; i < entry.Pilots.Count; i++)
                m_Builder.Append(i > 0 ? ", " : string.Empty).Append(entry.Pilots[i].Name);
            return m_Builder.ToString();
        }

        private static bool IsViewer(IMatchResultEntry entry, int viewerId)
        {
            for (int i = 0; i < entry.Pilots.Count; i++)
            {
                if (entry.Pilots[i].Id == viewerId && !entry.Pilots[i].IsBot)
                    return true;
            }
            return false;
        }

        private void BuildPanel()
        {
            if (m_Group != null)
                return;

            var rt = (RectTransform)transform;
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            m_Group = gameObject.GetComponent<CanvasGroup>();
            if (m_Group == null)
                m_Group = gameObject.AddComponent<CanvasGroup>();
            m_Group.alpha = 0f;
            m_Group.interactable = false;
            m_Group.blocksRaycasts = false;

            m_Panel = NewRect("Panel", rt);
            m_Panel.anchorMin = m_Panel.anchorMax = m_Panel.pivot = new Vector2(0.5f, 0.5f);
            m_Panel.sizeDelta = new Vector2(panelWidth, 0f);
            var plate = m_Panel.gameObject.AddComponent<Image>();
            plate.sprite = juice.plateSprite;
            plate.type = Image.Type.Sliced;
            plate.pixelsPerUnitMultiplier = 1f;
            plate.color = Alpha(Superficial35Palette.BackgroundElevated, 0.9f);
            plate.raycastTarget = false;

            var column = m_Panel.gameObject.AddComponent<VerticalLayoutGroup>();
            column.padding = new RectOffset(20, 20, 16, 16);
            column.spacing = 6f;
            column.childControlWidth = column.childControlHeight = true;
            column.childForceExpandWidth = true;
            column.childForceExpandHeight = false;
            m_Panel.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            var header = NewRect("Header", m_Panel);
            header.gameObject.AddComponent<LayoutElement>().minHeight = rowHeight * 0.8f;
            var headerRow = header.gameObject.AddComponent<HorizontalLayoutGroup>();
            headerRow.childControlWidth = headerRow.childControlHeight = true;
            headerRow.childForceExpandWidth = false;
            m_Title = NewText("Title", header, juice.headingFont, textSize * 1.1f, Superficial35Palette.Primary,
                TextAlignmentOptions.MidlineLeft);
            m_Title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            m_Unit = NewText("Unit", header, juice.bodyFont, textSize * 0.8f, Superficial35Palette.TextMuted,
                TextAlignmentOptions.MidlineRight);
            m_Unit.gameObject.AddComponent<LayoutElement>().preferredWidth = 220f;
        }

        private Row BuildRow()
        {
            var root = NewRect("Row", m_Panel);
            root.gameObject.AddComponent<LayoutElement>().minHeight = rowHeight;

            var frame = root.gameObject.AddComponent<Image>();
            frame.sprite = juice.frameSprite;
            frame.type = Image.Type.Sliced;
            frame.pixelsPerUnitMultiplier = 1f;
            frame.color = Superficial35Palette.Primary;
            frame.raycastTarget = false;

            var line = root.gameObject.AddComponent<HorizontalLayoutGroup>();
            line.padding = new RectOffset(10, 14, 4, 4);
            line.spacing = 12f;
            line.childAlignment = TextAnchor.MiddleLeft;
            line.childControlWidth = line.childControlHeight = true;
            line.childForceExpandWidth = false;

            var place = NewText("Place", root, juice.headingFont, textSize, Superficial35Palette.Primary,
                TextAlignmentOptions.MidlineLeft);
            place.gameObject.AddComponent<LayoutElement>().preferredWidth = 70f;

            var strip = NewRect("Strip", root).gameObject.AddComponent<Image>();
            strip.raycastTarget = false;
            strip.gameObject.AddComponent<LayoutElement>().preferredWidth = 8f;

            var name = NewText("Name", root, juice.headingFont, textSize, Superficial35Palette.White,
                TextAlignmentOptions.MidlineLeft);
            name.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            var value = NewText("Value", root, juice.headingFont, textSize, Superficial35Palette.White,
                TextAlignmentOptions.MidlineRight);
            value.gameObject.AddComponent<LayoutElement>().preferredWidth = 190f;

            return new Row { Root = root.gameObject, Frame = frame, Strip = strip, Place = place, Name = name, Value = value };
        }

        private static RectTransform NewRect(string objectName, Transform parent)
        {
            var rect = new GameObject(objectName, typeof(RectTransform)).GetComponent<RectTransform>();
            rect.SetParent(parent, false);
            rect.gameObject.layer = parent.gameObject.layer;
            return rect;
        }

        private static TextMeshProUGUI NewText(string objectName, Transform parent, TMP_FontAsset font, float size,
            Color color, TextAlignmentOptions alignment)
        {
            var text = NewRect(objectName, parent).gameObject.AddComponent<TextMeshProUGUI>();
            text.font = font;
            text.fontSize = size;
            text.color = color;
            text.alignment = alignment;
            text.textWrappingMode = TextWrappingModes.NoWrap;
            text.overflowMode = TextOverflowModes.Ellipsis;
            text.raycastTarget = false;
            return text;
        }

        private static Color Alpha(Color color, float alpha)
        {
            color.a = alpha;
            return color;
        }
    }
}
