using UnityEngine;
using UnityEngine.InputSystem;

namespace CQC.Game.UI.InputGlyphs
{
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