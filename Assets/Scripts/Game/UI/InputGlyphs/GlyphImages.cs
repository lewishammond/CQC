using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace CQC.Game.UI.InputGlyphs
{
    public abstract class GlyphImageBase : MonoBehaviour
    {
        [SerializeField] protected Image image;
        [SerializeField] protected InputGlyphCatalog catalog;

        protected void Show(InputGlyphSet set, string path)
        {
            if (!catalog.TryGetGlyph(set, path, out Sprite glyph) &&
                !(set != InputGlyphSet.GenericGamepad && catalog.TryGetGlyph(InputGlyphSet.GenericGamepad, path, out glyph)))
            {
                image.enabled = false;
                return;
            }

            image.enabled = true;
            image.sprite = glyph;
            image.color = ControlGlyphs.GetColor(set);
        }
    }

    public sealed class PlayerInputGlyphImage : GlyphImageBase
    {
        [SerializeField] private PlayerInput playerInput;
        [SerializeField] private InputActionReference action;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => ControlGlyphs.ControlsChanged -= Refresh;

        public void Refresh()
        {
            if (PlayerInputGlyphResolver.TryResolve(playerInput, catalog, action, out GlyphRequest request)) Show(request.Set, request.Path);
        }
    }

    public sealed class GenericGlyphImage : GlyphImageBase
    {
        [SerializeField] private InputGlyphSet glyphSet = InputGlyphSet.Xbox;
        [SerializeField] private InputActionReference action;

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            Refresh();
        }

        private void OnDisable() => ControlGlyphs.ControlsChanged -= Refresh;

        public void Refresh()
        {
            InputGlyphSet set = ControlGlyphs.TryGetOverride(out InputGlyphSet forced) ? First(forced) : glyphSet;
            string path = action?.action == null ? null : PlayerInputGlyphResolver.GetControlPathForGlyphSet(action.action, set);
            if (!string.IsNullOrEmpty(path)) Show(set, path);
        }

        private static InputGlyphSet First(InputGlyphSet sets)
        {
            foreach (InputGlyphSet set in InputGlyphSets.Enumerate(sets)) return set;
            return InputGlyphSet.GenericGamepad;
        }
    }
}
