using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.UI.InputGlyphs
{
    /// <summary>Global runtime presentation override for all input-glyph UI.</summary>
    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class ControlGlyphs
    {
        private const InputGlyphSet Everything = InputGlyphSet.KeyboardMouse |
                                                  InputGlyphSet.Xbox |
                                                  InputGlyphSet.PlayStation |
                                                  InputGlyphSet.Switch |
                                                  InputGlyphSet.Switch2 |
                                                  InputGlyphSet.SteamController |
                                                  InputGlyphSet.SteamDeck |
                                                  InputGlyphSet.GenericGamepad;

        private static InputGlyphSet shownControls = Everything;
        private static readonly Dictionary<InputGlyphSet, Color> colors = new Dictionary<InputGlyphSet, Color>();

        public static event Action ControlsChanged;

        public static InputGlyphSet ShownControls => shownControls;
        public static bool IsOverridden => shownControls != Everything;
        public static bool TryGetOverride(out InputGlyphSet controls)
        {
            controls = shownControls;
            return IsOverridden;
        }

        public static void ShowOnlyControlsFor(InputGlyphSet controls)
        {
            shownControls = controls & Everything;
            ControlsChanged?.Invoke();
        }

        public static void ShowAll()
        {
            shownControls = Everything;
            ControlsChanged?.Invoke();
        }

        public static void SetColor(InputGlyphSet set, Color color)
        {
            if (set == InputGlyphSet.GenericGamepad) set = InputGlyphSet.Xbox;
            colors[set] = color;
            ControlsChanged?.Invoke();
        }

        public static Color GetColor(InputGlyphSet set)
        {
            if (set == InputGlyphSet.GenericGamepad) set = InputGlyphSet.Xbox;
            return colors.TryGetValue(set, out Color color) ? color : Color.white;
        }

        public static string FormatTag(InputGlyphSet set, string tag)
        {
            Color color = GetColor(set);
            if (color == Color.white) return tag;
            // TMP sprites opt out of surrounding rich-text colours unless tint is enabled.
            int end = tag.LastIndexOf('>');
            tag = tag.Insert(end, " tint=1");
            return $"<color=#{ColorUtility.ToHtmlStringRGBA(color)}>{tag}</color>";
        }
    }
}
