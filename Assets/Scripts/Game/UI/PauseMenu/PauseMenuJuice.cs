using CQC.Game.Menu.MainMenu;
using Eflatun.SceneReference;
using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.PauseMenu
{
    /// <summary>Assets, scenes and layout of the in-match pause menu. Loaded by Addressables address <see cref="Address"/>.</summary>
    [CreateAssetMenu(menuName = "CQC/UI/Pause Menu Juice", fileName = "PauseMenuJuice")]
    public sealed class PauseMenuJuice : ScriptableObject
    {
        public const string Address = "PauseMenuJuice";

        [Header("Shared with the main menu")]
        [Tooltip("Fonts, plates, button look, focus brackets, motion and the settings screen's layout.")]
        public MainMenuJuice menu;
        [Tooltip("A \"[input] Label\" hint (TMP + CanvasGroup + EventSystemGlyphText + PromptClick), cloned for the hint bar and the settings screen.")]
        public CanvasGroup hintTemplate;
        [Tooltip("UI actions for the EventSystem the pause menu makes when the match has none (CQC.inputactions).")]
        public InputActionAsset uiActions;

        [Header("Scenes")]
        [Tooltip("Loads a match from GameStartupInfo (Restart).")]
        public SceneReference loadingScene;
        [Tooltip("The title screen (Quit to Menu).")]
        public SceneReference mainMenuScene;
        [Tooltip("Material for the wipe curtain. Empty keeps the default.")]
        public Material curtainMaterial;

        [Header("Layout (1080p reference pixels)")]
        [Tooltip("Dim over the match: the darkest Cyan-family swatch (Teal). Must stay a Superficial35 swatch.")]
        public Color dimTint = new(41f / 255f, 82f / 255f, 78f / 255f); // Teal
        [Range(0f, 1f)] public float dimAlpha = 0.72f;
        [Min(0f)] public float titleSize = 96f;
        public Vector2 titlePadding = new(40f, 10f);
        [Tooltip("Title plate centre height from screen centre.")]
        public float titleY = 300f;
        [Tooltip("Top of the button column from screen centre.")]
        public float columnTop = 160f;
        [Tooltip("Top of the confirm buttons from screen centre; the question sits above them.")]
        public float confirmTop = 70f;
        [Tooltip("Space between the question and the confirm buttons.")]
        [Min(0f)] public float questionGap = 36f;
        [Min(0f)] public float questionSize = 40f;
        [Tooltip("Hint bar height from the bottom edge (clear of the match timer).")]
        public float hintsY = 150f;
        [Min(0f)] public float hintSpacing = 48f;

        [Header("Input")]
        [Tooltip("Seconds after opening before Start can close it again (stops a held press flickering it).")]
        [Min(0f)] public float toggleGrace = 0.2f;
    }
}
