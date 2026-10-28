using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.UI.InputGlyphs
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class GenericInputGlyphText : MonoBehaviour
    {
        [SerializeField] private TMP_Text text;
        [SerializeField] private InputGlyphCatalog catalog;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString templateText = new();
        [SerializeField] private InputActionReference action;
        [SerializeField] private InputGlyphSet glyphSets = InputGlyphSet.KeyboardMouse | InputGlyphSet.Xbox | InputGlyphSet.PlayStation | InputGlyphSet.Switch;
        [SerializeField] private string separator = " / ";
        [Tooltip("List every binding of each controller type (\"[A] or [B]\"). When off, only the first binding per type is shown.")]
        [SerializeField] private bool showAllBindingsPerType = true;
        [Tooltip("Show only the last-used device's glyphs instead of the Glyph Sets list. For prompts any device can answer.")]
        [SerializeField] private bool followLastUsedDevice;

        private readonly List<string> paths = new();

        private void OnEnable()
        {
            ControlGlyphs.ControlsChanged += Refresh;
            LocaleEvents.Changed += Refresh;
            LastUsedInputDevice.Changed += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            LocaleEvents.Changed -= Refresh;
            LastUsedInputDevice.Changed -= Refresh;
        }

        /// <summary>Sets everything up from code, for UI built at runtime, and refreshes.</summary>
        public void Configure(TMP_Text targetText, InputGlyphCatalog glyphCatalog, LocalizedString template,
            InputActionReference inputAction, InputGlyphSet sets, bool followLastUsed = false)
        {
            text = targetText;
            catalog = glyphCatalog;
            templateText = template ?? new LocalizedString();
            action = inputAction;
            glyphSets = sets;
            followLastUsedDevice = followLastUsed;
            Refresh();
        }

        private void Reset()
        {
            Refresh();
        }

        private void OnValidate()
        {
            Refresh();
        }

        public void Refresh()
        {
            if (text == null || catalog == null || action?.action == null)
            {
                return;
            }

            InputGlyphSet sets = ControlGlyphs.TryGetOverride(out InputGlyphSet forced) ? forced : glyphSets;
            if (followLastUsedDevice && Application.isPlaying)
            {
                sets = LastUsedInputDevice.Current;
            }
            StringBuilder tags = new();
            TMP_SpriteAsset spriteAsset = null;
            foreach (InputGlyphSet glyphSet in InputGlyphSets.Enumerate(sets))
            {
                PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action.action, glyphSet, paths);
                if (paths.Count == 0)
                {
                    continue;
                }

                if (!showAllBindingsPerType && paths.Count > 1)
                {
                    paths.RemoveRange(1, paths.Count - 1);
                }

                if (!catalog.TryGetTextGlyph(glyphSet, PlayerInputGlyphResolver.FirstSegment(paths[0]), out _, out TMP_SpriteAsset glyphSpriteAsset)
                    || !InputGlyphTextFormatter.TryBuildList(catalog, glyphSet, paths, out string list))
                {
                    continue;
                }

                spriteAsset ??= glyphSpriteAsset;

                if (tags.Length > 0)
                {
                    tags.Append(separator);
                }

                tags.Append(list);
            }

            if (spriteAsset == null)
            {
                return;
            }

            text.spriteAsset = spriteAsset;
            text.text = templateText.Resolve().Replace("[input]", tags.ToString(), StringComparison.Ordinal);
        }
    }
}
