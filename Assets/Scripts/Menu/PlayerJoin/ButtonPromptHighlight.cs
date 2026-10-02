using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    /// <summary>Lights up a button prompt's outline while its owning player holds the shown key or button.</summary>
    [DisallowMultipleComponent]
    public sealed class ButtonPromptHighlight : MonoBehaviour
    {
        [SerializeField] private Graphic background;
        [SerializeField] private Color outlineColor = Color.white;
        [SerializeField, Min(0f)] private float outlineSize = 4f;

        private PlayerJoinInputGlyphText[] glyphs;
        private ButtonPromptOutlineEffect outline;

        private void Awake()
        {
            if (background == null)
                background = GetComponent<Graphic>();

            glyphs = GetComponentsInChildren<PlayerJoinInputGlyphText>(true);
            outline = background.gameObject.AddComponent<ButtonPromptOutlineEffect>();
            outline.Configure(outlineColor, outlineSize);
            outline.enabled = false;
        }

        private void OnDisable() => outline.enabled = false;

        private void Update()
        {
            bool pressed = false;
            foreach (PlayerJoinInputGlyphText glyph in glyphs)
            {
                if (glyph.IsShownControlPressed())
                {
                    pressed = true;
                    break;
                }
            }

            if (outline.enabled != pressed)
                outline.enabled = pressed;
        }
    }
}
