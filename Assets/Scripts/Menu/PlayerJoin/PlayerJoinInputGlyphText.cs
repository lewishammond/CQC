using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using CQC.Game.UI.InputGlyphs;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways, DisallowMultipleComponent]
    public sealed class PlayerJoinInputGlyphText : MonoBehaviour
    {
        private static readonly Regex Token = new(@"\[Input:(?<action>[^\]]+)\]",
            RegexOptions.Compiled | RegexOptions.IgnoreCase);

        [SerializeField] private TMP_Text text;
        [SerializeField] private InputActionAsset actions;
        [SerializeField] private InputGlyphCatalog catalog;
        [SerializeField, Tooltip("Edit the text in the UI string table.")] private LocalizedString templateText = new();
        [SerializeField, SingleGlyphSet] private InputGlyphSet previewControllerType;
        [Tooltip("Label this glyph sits beside. The glyph is sized relative to it, like an inline glyph in a line of text.")]
        [SerializeField] private TMP_Text matchFontSizeOf;
        [Tooltip("Largest the glyph may grow, as a multiple of the label's font size. It also shrinks to fit its own rect, so a wide glyph cannot run into the label.")]
        [SerializeField, Min(1f)] private float maxGlyphScale = 2f;
        [Tooltip("Size of inline glyph sprites as a percentage of the surrounding text's font size. Sprites otherwise read smaller than the text's cap height.")]
        [SerializeField, Range(50f, 250f)] private float glyphSizePercent = 100f;

        private readonly List<string> paths = new();
        private PlayerJoinUI playerJoinUI;

        private void Awake() => playerJoinUI = GetComponentInParent<PlayerJoinUI>();
        private void OnEnable()
        {
            if (playerJoinUI == null)
                playerJoinUI = GetComponentInParent<PlayerJoinUI>();

            ControlGlyphs.ControlsChanged += Refresh;

            LocaleEvents.Changed += Refresh;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            ControlGlyphs.ControlsChanged -= Refresh;
            LocaleEvents.Changed -= Refresh;
            if (playerJoinUI != null)
                playerJoinUI.PlayerChanged -= Refresh;
        }
        // Localization reads (SelectedLocale) call SendMessage, which is illegal inside OnValidate, so defer a frame.
        private void OnValidate()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null)
                    Refresh();
            };
#endif
        }

        public void Refresh()
        {
            if (text == null || actions == null || catalog == null)
                return;

            string template = templateText.Resolve();
            if (template == null)
                return;

            text.text = Token.Replace(template, match =>
            {
                string actionName = match.Groups["action"].Value;
                if (!TryResolveAll(actionName, out InputGlyphSet set, paths)
                    || !InputGlyphTextFormatter.TryBuildList(catalog, set, paths, out string tags))
                    return match.Value;
                if (!Mathf.Approximately(glyphSizePercent, 100f))
                    tags = $"<size={glyphSizePercent}%>{tags}</size>";
                return tags;
            });

            Match first = Token.Match(template);
            if (first.Success
                && TryResolve(first.Groups["action"].Value, out GlyphRequest request)
                && catalog.TryGetTextGlyph(request.Set, request.Path, out _, out TMP_SpriteAsset asset))
                text.spriteAsset = asset;

            MatchLabelFontSize();
        }

        // A sprite scales with the font size. Sizing the glyph to the label alone made it too small to read, and an
        // unbounded size let wide glyphs (LB, RB) run into the label, so let it grow up to a multiple of the label
        // size and auto-shrink to fit its own rect.
        /// <summary>True while any control shown by this glyph is held on one of this view's player's own devices.</summary>
        public bool IsShownControlPressed()
        {
            if (!Application.isPlaying || playerJoinUI == null || !playerJoinUI.HasValidPlayer)
                return false;

            foreach (string entry in paths)
            {
                int start = 0;
                while (start <= entry.Length)
                {
                    int end = entry.IndexOf(PlayerInputGlyphResolver.GroupSeparator, start);
                    if (end < 0)
                        end = entry.Length;

                    if (IsPathPressed(entry.AsSpan(start, end - start)))
                        return true;
                    start = end + 1;
                }
            }

            return false;
        }

        private bool IsPathPressed(ReadOnlySpan<char> path)
        {
            // "<Keyboard>/a" -> "a": the device is already known, so look the control up relative to it.
            int slash = path.IndexOf('/');
            if (slash < 0)
                return false;

            string relative = path.Slice(slash + 1).ToString();
            foreach (InputDevice device in playerJoinUI.Player.InputUser.pairedDevices)
            {
                if (device.TryGetChildControl<ButtonControl>(relative)?.isPressed == true)
                    return true;
            }

            return false;
        }

        private void MatchLabelFontSize()
        {
            if (matchFontSizeOf == null)
                return;

            matchFontSizeOf.ForceMeshUpdate();
            var labelSize = matchFontSizeOf.fontSize;
            text.enableAutoSizing = true;
            text.fontSizeMin = labelSize * 0.5f;
            text.fontSizeMax = labelSize * maxGlyphScale;
        }

        private bool TryResolve(string actionName, out GlyphRequest request)
        {
            request = default;
            if (!TryResolveAll(actionName, out InputGlyphSet set, paths))
                return false;

            request = new GlyphRequest(set, PlayerInputGlyphResolver.FirstSegment(paths[0]));
            return true;
        }

        private bool TryResolveAll(string actionName, out InputGlyphSet set, List<string> results)
        {
            set = InputGlyphSet.None;
            results.Clear();
            if (!Application.isPlaying && previewControllerType != InputGlyphSet.None)
            {
                InputAction action = actions.FindAction(actionName);
                if (action == null)
                    return false;

                set = previewControllerType;
                PlayerInputGlyphResolver.GetControlPathsForGlyphSet(action, set, results);
                return results.Count > 0;
            }

            return playerJoinUI != null && playerJoinUI.HasValidPlayer
                && PlayerInputGlyphResolver.TryResolveAll(playerJoinUI.Player.InputUser,
                    actions, catalog, actionName, out set, results);
        }
    }
}
