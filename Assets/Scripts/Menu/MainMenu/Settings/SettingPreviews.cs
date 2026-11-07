using System.Collections.Generic;
using CQC.Game.Localization;
using CQC.Game.UI.Palette;
using CQC.Settings;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// A live example shown in the empty space right of the settings rows while a row is focused (screen shake
    /// shakes a little scene, Team colours shows the player colours, ...). Each reads the live value from
    /// <see cref="GameSettingsHub.Current"/>, so it changes as the player steps the setting.
    /// </summary>
    internal abstract class SettingPreview
    {
        protected MainMenuJuice Juice { get; private set; }
        protected RectTransform Root { get; private set; }

        /// <summary>Builds the preview under <paramref name="parent"/> (the preview frame) and hides it.</summary>
        public void Build(RectTransform parent, MainMenuJuice juice)
        {
            Juice = juice;
            Root = MainMenuController.CreateRect(GetType().Name, parent, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(Root);
            BuildContent();
            Root.gameObject.SetActive(false);
        }

        public void SetVisible(bool visible)
        {
            if (Root.gameObject.activeSelf == visible)
                return;
            Root.gameObject.SetActive(visible);
            if (visible)
                Restart();
        }

        protected abstract void BuildContent();

        /// <summary>Called when the preview comes into view.</summary>
        protected virtual void Restart() { }

        /// <summary>Called every frame while visible, with unscaled delta time.</summary>
        public abstract void Tick(float dt);

        /// <summary>Which preview a field shows, by field name; null when it has none.</summary>
        public static SettingPreview For(string fieldName) => fieldName switch {
            nameof(GameSettings.ColourBlind) => new TeamColoursPreview(),
            nameof(GameSettings.ScreenShake) => new ShakePreview(),
            nameof(GameSettings.ScreenFlash) => new FlashPreview(),
            nameof(GameSettings.ReduceMotion) => new MotionPreview(),
            nameof(GameSettings.HudScale) or nameof(GameSettings.HudOpacity) => new HudPreview(),
            _ => null,
        };

        // ---------------------------------------------------------------- Shared bits

        /// <summary>A little arena: dark space with a ship in the middle. Returns the part that moves with "the camera".</summary>
        protected RectTransform Scene(RectTransform parent, Color ship)
        {
            var world = MainMenuController.CreateRect("World", parent, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(world);
            for (int i = 0; i < 14; i++) {
                // Fixed star layout (seeded), so the scene is the same every time.
                var star = MainMenuController.CreateRect("Star", world, new Vector2(Hash(i, 1), Hash(i, 2)));
                star.sizeDelta = Vector2.one * (i % 3 == 0 ? 4f : 2f);
                MainMenuController.AddPlate(star, i % 4 == 0 ? Superficial35Palette.Mint : Superficial35Palette.Ice, 0.8f, null).raycastTarget = false;
            }
            Ship(world, Vector2.zero, ship, 34f);
            return world;
        }

        /// <summary>A ship stand-in: a diamond in <paramref name="colour"/> with a dark edge.</summary>
        protected static RectTransform Ship(RectTransform parent, Vector2 position, Color colour, float size)
        {
            var edge = MainMenuController.CreateRect("Ship", parent, new Vector2(0.5f, 0.5f));
            edge.sizeDelta = Vector2.one * (size + 6f);
            edge.anchoredPosition = position;
            edge.localRotation = Quaternion.Euler(0f, 0f, 45f);
            MainMenuController.AddPlate(edge, Superficial35Palette.Black, 1f, null).raycastTarget = false;
            var body = MainMenuController.CreateRect("Body", edge, new Vector2(0.5f, 0.5f));
            body.sizeDelta = Vector2.one * size;
            MainMenuController.AddPlate(body, colour, 1f, null).raycastTarget = false;
            return edge;
        }

        protected TMP_Text Label(RectTransform parent, string text, float size, Color colour)
        {
            var label = MainMenuController.CreateText("Label", parent, Juice.headingFont, size, colour);
            label.text = text;
            label.alignment = TextAlignmentOptions.Center;
            label.raycastTarget = false;
            return label;
        }

        private static float Hash(int i, int salt) => Mathf.Repeat(Mathf.Sin(i * 12.9898f + salt * 78.233f) * 43758.547f, 0.9f) + 0.05f;

        protected static float EaseOut(float t) => 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);
    }

    /// <summary>Team colours mode: the four player colours as ships, labelled P1-P4.</summary>
    internal sealed class TeamColoursPreview : SettingPreview
    {
        private readonly List<Color> m_Colours = new();
        private readonly List<Image> m_Bodies = new();

        protected override void BuildContent()
        {
            for (int i = 0; i < 4; i++) {
                float x = (i - 1.5f) * 110f;
                var ship = Ship(Root, new Vector2(x, 24f), Superficial35Palette.White, 46f);
                m_Bodies.Add(ship.GetChild(0).GetComponent<Image>());
                var label = Label(Root, TextTables.Ui("Settings.Preview.Player", i + 1), 30f, Superficial35Palette.Text);
                var rect = label.rectTransform;
                MainMenuController.SetAnchors(rect, new Vector2(0.5f, 0.5f));
                rect.sizeDelta = new Vector2(100f, 40f);
                rect.anchoredPosition = new Vector2(x, -60f);
            }
        }

        public override void Tick(float dt)
        {
            SettingSwatches.Fill(nameof(GameSettings.ColourBlind), GameSettingsHub.Current.ColourBlind, m_Colours);
            for (int i = 0; i < m_Bodies.Count && i < m_Colours.Count; i++)
                m_Bodies[i].color = m_Colours[i];
        }
    }

    /// <summary>Screen shake: the scene takes a hit every couple of seconds, shaken by the setting's amount.</summary>
    internal sealed class ShakePreview : SettingPreview
    {
        private const float k_Period = 1.6f, k_Length = 0.45f, k_Amplitude = 22f;
        private RectTransform m_World;
        private float m_Time;

        protected override void BuildContent() => m_World = Scene(Root, Superficial35Palette.Blue);

        protected override void Restart() => m_Time = k_Period - 0.3f;

        public override void Tick(float dt)
        {
            m_Time += dt;
            float t = m_Time % k_Period;
            float strength = t < k_Length ? (1f - t / k_Length) * k_Amplitude * GameSettingsHub.Current.ScreenShake : 0f;
            m_World.anchoredPosition = strength > 0f ? Random.insideUnitCircle * strength : Vector2.zero;
        }
    }

    /// <summary>Screen flash: the scene flashes white every couple of seconds, as bright as the setting allows.</summary>
    internal sealed class FlashPreview : SettingPreview
    {
        private const float k_Period = 1.6f, k_Length = 0.35f, k_Peak = 0.85f;
        private Image m_Flash;
        private float m_Time;

        protected override void BuildContent()
        {
            Scene(Root, Superficial35Palette.Red);
            var flash = MainMenuController.CreateRect("Flash", Root, Vector2.zero, new Vector2(0.5f, 0.5f));
            MainMenuController.Stretch(flash);
            m_Flash = MainMenuController.AddPlate(flash, Superficial35Palette.White, 0f, null);
            m_Flash.raycastTarget = false;
        }

        protected override void Restart() => m_Time = k_Period - 0.3f;

        public override void Tick(float dt)
        {
            m_Time += dt;
            float t = m_Time % k_Period;
            var c = m_Flash.color;
            c.a = t < k_Length ? (1f - t / k_Length) * k_Peak * GameSettingsHub.Current.ScreenFlash : 0f;
            m_Flash.color = c;
        }
    }

    /// <summary>Reduce motion: two menu plates slide and pop in, by the menu's own (reduced) amounts.</summary>
    internal sealed class MotionPreview : SettingPreview
    {
        private const float k_Period = 1.8f, k_Length = 0.45f;
        private readonly RectTransform[] m_Plates = new RectTransform[3];
        private readonly Vector2[] m_Rest = new Vector2[3];
        private float m_Time;

        protected override void BuildContent()
        {
            for (int i = 0; i < m_Plates.Length; i++) {
                var plate = MainMenuController.CreateRect("Plate", Root, new Vector2(0.5f, 0.5f));
                plate.sizeDelta = new Vector2(300f, 46f);
                m_Rest[i] = new Vector2(0f, 60f - i * 60f);
                plate.anchoredPosition = m_Rest[i];
                MainMenuController.AddPlate(plate, i == 0 ? Juice.focused.background : Juice.idle.background, 1f, Juice.plateSprite).raycastTarget = false;
                m_Plates[i] = plate;
            }
        }

        protected override void Restart() => m_Time = 0f;

        public override void Tick(float dt)
        {
            m_Time += dt;
            float cycle = m_Time % k_Period;
            for (int i = 0; i < m_Plates.Length; i++) {
                float t = EaseOut((cycle - i * 0.08f) / k_Length);
                m_Plates[i].anchoredPosition = m_Rest[i] - new Vector2(0f, Juice.SlideUp * (1f - t));
                float settle = i == 0 ? Mathf.Lerp(Juice.FocusSettleFrom, 1f, t) : 1f;
                m_Plates[i].localScale = Vector3.one * settle;
            }
        }
    }

    /// <summary>HUD scale and opacity: a small HUD over the scene, sized and faded by the settings.</summary>
    internal sealed class HudPreview : SettingPreview
    {
        private const float k_BaseScale = 0.55f;
        private RectTransform m_Hud;
        private CanvasGroup m_Group;

        protected override void BuildContent()
        {
            Scene(Root, Superficial35Palette.Blue);
            m_Hud = MainMenuController.CreateRect("Hud", Root, Vector2.zero, Vector2.zero);
            m_Hud.sizeDelta = new Vector2(360f, 90f);
            m_Hud.anchoredPosition = new Vector2(16f, 16f);
            m_Group = m_Hud.gameObject.AddComponent<CanvasGroup>();
            // Health pips and a shield bar, like the player HUD.
            for (int i = 0; i < 8; i++) {
                var pip = MainMenuController.CreateRect("Pip", m_Hud, Vector2.zero, Vector2.zero);
                pip.sizeDelta = new Vector2(32f, 30f);
                pip.anchoredPosition = new Vector2(i * 40f, 46f);
                MainMenuController.AddPlate(pip, i < 6 ? Superficial35Palette.Green : Superficial35Palette.Black, 1f, null).raycastTarget = false;
            }
            var bar = MainMenuController.CreateRect("Shield", m_Hud, Vector2.zero, Vector2.zero);
            bar.sizeDelta = new Vector2(312f, 18f);
            bar.anchoredPosition = new Vector2(0f, 12f);
            MainMenuController.AddPlate(bar, Superficial35Palette.Cyan, 1f, null).raycastTarget = false;
        }

        public override void Tick(float dt)
        {
            var s = GameSettingsHub.Current;
            m_Hud.localScale = Vector3.one * (k_BaseScale * Mathf.Clamp(s.HudScale, 0.5f, 2f));
            m_Group.alpha = Mathf.Clamp(s.HudOpacity, 0.1f, 1f);
        }
    }
}
