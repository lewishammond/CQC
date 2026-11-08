using System;
using CQC.Game.ShipDefinition;
using CQC.Game.UI.MatchIntro;
using CQC.Game.UI.Palette;
using TMPro;
using UnityEngine;

namespace CQC.Game.Menu.MainMenu
{
    /// <summary>
    /// Every look and timing of the main menu: layout, motion, the flyby traffic behind it, the
    /// demo's wishlist banner and the credits. Sizes are reference pixels (1080p, canvas scaled by height) unless noted.
    /// </summary>
    [CreateAssetMenu(fileName = "MainMenuJuice", menuName = "CQC/UI/Main Menu Juice")]
    public sealed class MainMenuJuice : ScriptableObject
    {
        [Header("Art")]
        public TMP_FontAsset headingFont;
        public TMP_FontAsset bodyFont;
        [Tooltip("9-sliced pixel plate (Sprites/UI/MapSelect/PixelPlate).")] public Sprite plateSprite;
        [Tooltip("9-sliced pixel frame (Sprites/UI/MapSelect/PixelFrame).")] public Sprite frameSprite;

        [Header("Beat Grid")]
        [Min(0.05f)] public float beat = 0.5f;

        [Header("Entrance (menu standard)")]
        [Min(0.01f)] public float partIn = 0.28f;
        [Min(0.01f)] public float partOut = 0.16f;
        public float slideUp = 18f;
        [Min(0f)] public float stagger = 0.04f;

        [Header("Title")]
        [Tooltip("Beats after the wipe opens before the title starts rolling in.")]
        [Min(0f)] public float titleDelayBeats = 1f;
        [Tooltip("Beats the letter roll takes.")]
        [Min(0.25f)] public float titleRollBeats = 2f;
        public float titleFontSize = 96f;
        public Vector2 titlePadding = new(40f, 12f);
        [Tooltip("Top-left of the title plate, from the screen's top-left corner.")]
        public Vector2 titleOffset = new(160f, -170f);
        public float subtitleFontSize = 30f;

        [Header("Menu Column")]
        [Tooltip("Beats after the title starts before the buttons stagger in.")]
        [Min(0f)] public float buttonsDelayBeats = 2.5f;
        public Vector2 buttonSize = new(460f, 76f);
        public float buttonSpacing = 14f;
        [Tooltip("Top-left of the first button, from the screen's top-left corner.")]
        public Vector2 columnOffset = new(160f, -400f);
        public float buttonFontSize = 40f;
        public float buttonTagFontSize = 22f;
        public float buttonTextInset = 32f;
        public MenuButtonColors idle = new(Superficial35Palette.Ink, Superficial35Palette.Ice);
        public MenuButtonColors focused = new(Superficial35Palette.Cyan, Superficial35Palette.Black);
        public MenuButtonColors pressed = new(Superficial35Palette.Ice, Superficial35Palette.Black);
        public MenuButtonColors disabled = new(Superficial35Palette.Plum, Superficial35Palette.Gray);
        [Range(0f, 1f)] public float idlePlateAlpha = 0.85f;
        [Min(0f)] public float colorFade = 0.08f;
        [Tooltip("Focused button settles from this scale (Normal tier, at most 1.15).")]
        [Range(1f, 1.15f)] public float focusSettleFrom = 1.06f;
        public BracketStyle focusBrackets = new() {
            strokeWeight = 8f, bracketArm = 24f, bracketGap = 8f, bracketLockFrom = 18f,
            bracketPulse = 10f, bracketPulseDuration = 0.22f, partIn = 0.2f,
        };

        [Header("Hint Bar")]
        [Tooltip("Text with [Input:Map/Action] tokens, from the UI table.")]
        public string selectHintKey = "MainMenu.HintSelect";

        [Header("Flybys")]
        [Tooltip("Ships that fly past. Each pass picks a random one.")]
        public ShipRoster roster;
        [Tooltip("How many ship objects are built up front. Passes wait while all are flying.")]
        [Min(1)] public int poolSize = 8;
        [Tooltip("Beats between passes, picked at random in this range.")]
        public Vector2 passIntervalBeats = new(3f, 7f);
        [Tooltip("Beats after the wipe opens before the first pass.")]
        [Min(0f)] public float firstPassBeats = 3f;
        [Tooltip("World units per second.")] public Vector2 speedRange = new(7f, 12f);
        [Tooltip("World scale of a flyby ship sprite.")] public float shipScale = 0.7f;
        [Tooltip("Degrees to add so the sprite's nose points along its path (sprites drawn facing up need -90).")]
        public float spriteFacing = -90f;
        [Tooltip("How far outside the view a pass starts and ends, in world units.")]
        [Min(0f)] public float offscreenMargin = 6f;
        [Tooltip("How far a pass bows away from a straight line, as a fraction of its length.")]
        [Range(0f, 0.5f)] public float curve = 0.18f;
        [Header("Pass Weights")]
        [Min(0f)] public float singleWeight = 3f;
        [Min(0f)] public float pairWeight = 2f;
        [Min(0f)] public float chaseWeight = 2f;
        [Tooltip("Wingman offset behind and beside the lead, in world units (back, side).")]
        public Vector2 wingmanOffset = new(3f, 2.6f);
        [Tooltip("How far behind the lead the chaser flies, in world units.")]
        [Min(0f)] public float chaseGap = 8f;

        [Header("Engines")]
        [Tooltip("Throttle the real engine flames burn at during a pass.")]
        [Range(0f, 1f)] public float engineThrottle = 1f;
        public int shipSortingOrder = 10;

        [Header("Wishlist (Demo builds only)")]
        [Tooltip("Steam app id of the full game. 480 is Valve's test app: set the real id before shipping.")]
        public uint steamAppId = 480;
        [Tooltip("Store page opened in the browser when the Steam overlay isn't available.")]
        public string storeUrl = "https://store.steampowered.com/app/480/";
        public Vector2 bannerSize = new(440f, 132f);
        [Tooltip("Top-right of the banner, from the screen's top-right corner.")]
        public Vector2 bannerOffset = new(-80f, -80f);
        public float bannerEdgeWidth = 8f;
        [Tooltip("Beats after the buttons start before the banner slides in.")]
        [Min(0f)] public float bannerDelayBeats = 1f;

        [Header("Credits")]
        [Tooltip("Who to credit. Edit the asset; headings and notes are String Table entries.")]
        public CreditsData credits;
        public Vector2 creditsPanelSize = new(900f, 640f);
        [Tooltip("Reference pixels per second the credits scroll.")] public float creditsScrollSpeed = 40f;
        [Tooltip("Seconds the credits rest at the top before scrolling.")] [Min(0f)] public float creditsHold = 1.5f;
        public float creditsHeadingSize = 34f;
        public float creditsLineSize = 30f;
        [Range(0f, 1f)] public float creditsDimAlpha = 0.6f;

        [Header("Settings")]
        [Tooltip("Where the SETTINGS title plate sits (higher than the main menu's title, to give the rows room).")]
        public Vector2 settingsTitleOffset = new(160f, -90f);
        [Tooltip("Gap between the title block and the category strip.")] public float settingsTabsTop = 150f;
        public float settingsTabFontSize = 34f;
        public float settingsTabSpacing = 44f;
        [Tooltip("Height of the Cyan underline under the open category.")] public float settingsTabUnderline = 6f;
        [Tooltip("Gap between the category strip and the first row.")] public float settingsRowsTop = 36f;
        [Tooltip("Gap kept between the last visible row and the hint bar; rows past it scroll.")] public float settingsRowsBottom = 32f;
        [Tooltip("How fast the row list scrolls to keep the selected row in view (higher = snappier).")] [Min(1f)] public float settingsScrollSharpness = 14f;
        public Vector2 settingsRowSize = new(980f, 62f);
        public float settingsRowSpacing = 10f;
        public float settingsLabelSize = 32f;
        public float settingsValueSize = 30f;
        [Tooltip("Width of the value area at the right of a row.")] public float settingsValueWidth = 430f;
        [Tooltip("Width kept for each < > arrow.")] public float settingsArrowWidth = 34f;
        [Min(1)] public int settingsPips = 10;
        public Vector2 settingsPipSize = new(16f, 22f);
        public float settingsPipGap = 5f;
        [Tooltip("Width of a slider's number column, right of the ticks.")] public float settingsSliderNumberWidth = 96f;
        [Tooltip("Gap between a slider's ticks and its number.")] public float settingsSliderNumberGap = 14f;
        [Tooltip("Width of the scroll bar right of the rows.")] public float settingsScrollBarWidth = 6f;
        [Tooltip("Gap between the rows and the scroll bar.")] public float settingsScrollBarGap = 14f;
        [Tooltip("Gap between the category tabs and the LB / RB prompts either side.")] public float settingsTabPromptGap = 28f;
        [Tooltip("Gap between the rows' scroll bar and the description / preview column.")] public float settingsSideGap = 56f;
        [Tooltip("Width of the description / preview column right of the rows.")] public float settingsSideWidth = 560f;
        [Tooltip("Size of the description text.")] public float settingsDescriptionSize = 30f;
        [Tooltip("Height of the live example box under the description.")] public float settingsPreviewHeight = 315f;
        [Tooltip("Gap between hint-bar prompts.")] public float settingsHintSpacing = 48f;
        public Vector2 settingsConfirmButtonSize = new(340f, 64f);
        [Tooltip("Seconds the Saved confirmation stays up.")] [Min(0f)] public float settingsSavedHold = 1.2f;
        [Range(1f, 1.15f)] public float settingsValueSettleFrom = 1.1f;
        [Tooltip("Seconds the player has to keep a display change before it reverts.")] [Min(1f)] public float settingsKeepSeconds = 10f;
        [Tooltip("Seconds menu input stays off after a rebind, so the bound press doesn't also click.")] [Min(0f)] public float settingsRebindSettle = 0.25f;

        [Header("Playlists")]
        [Tooltip("Height of the saved-playlist list; rows past it scroll. Layout otherwise follows the Settings values above.")]
        [Min(100f)] public float playlistsListHeight = 600f;

        [Header("Background")]
        [Tooltip("Camera drift in world units per second, so the sky's parallax layers slide slowly.")]
        public Vector2 cameraDrift = new(0.35f, 0.12f);

        // Motion amounts with the Reduce motion setting applied (Accessibility tab). Use these, not the raw fields.
        public float SlideUp => slideUp * CQC.Game.Settings.AccessibilitySettings.MotionScale;
        public float FocusSettleFrom => Mathf.Lerp(1f, focusSettleFrom, CQC.Game.Settings.AccessibilitySettings.MotionScale);
        public float ValueSettleFrom => Mathf.Lerp(1f, settingsValueSettleFrom, CQC.Game.Settings.AccessibilitySettings.MotionScale);
        public Vector2 CameraDrift => cameraDrift * CQC.Game.Settings.AccessibilitySettings.MotionScale;
    }

    [Serializable]
    public struct MenuButtonColors
    {
        public Color background;
        public Color foreground;

        public MenuButtonColors(Color background, Color foreground)
        {
            this.background = background;
            this.foreground = foreground;
        }
    }
}
