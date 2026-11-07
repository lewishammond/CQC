using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Users;

namespace CQC.Game.UI.InputGlyphs
{
    public readonly struct GlyphRequest
    {
        public GlyphRequest(InputGlyphSet s, string p)
        {
            Set = s;
            Path = p;
        }

        public InputGlyphSet Set { get; }
        public string Path { get; }
    }

    [Unity.Scripting.LifecycleManagement.AutoStaticsCleanup]
    public static partial class PlayerInputGlyphResolver
    {
        private const string GamepadPrefix = "<Gamepad>";
        private const string KeyboardPrefix = "<Keyboard>";

        /// <summary>Separates the parts of a composite binding (e.g. W|S) inside one entry of a path list.</summary>
        public const char GroupSeparator = '|';

        private static readonly List<string> Scratch = new();
        private static readonly List<string> Parts = new();

        /// <summary>The first control path of a path-list entry (the entry itself unless it is a composite group).</summary>
        public static string FirstSegment(string entry)
        {
            var index = entry?.IndexOf(GroupSeparator) ?? -1;
            return index < 0 ? entry : entry.Substring(0, index);
        }

        public static bool TryResolve(InputUser user, InputActionAsset actions, InputGlyphCatalog catalog, string actionIdOrName, out GlyphRequest request)
        {
            request = default;
            if (!TryResolveAll(user, actions, catalog, actionIdOrName, out var set, Scratch))
                return false;

            request = new GlyphRequest(set, FirstSegment(Scratch[0]));
            return true;
        }

        public static bool TryResolve(PlayerInput input, InputGlyphCatalog catalog, InputActionReference reference, out GlyphRequest request)
        {
            return TryResolve(input, catalog, reference?.action?.id.ToString(), out request);
        }

        public static bool TryResolve(PlayerInput input, InputGlyphCatalog catalog, string actionIdOrName, out GlyphRequest request)
        {
            request = default;
            if (!TryResolveAll(input, catalog, actionIdOrName, out var set, Scratch))
                return false;

            request = new GlyphRequest(set, FirstSegment(Scratch[0]));
            return true;
        }

        /// <summary>Resolves the glyph set for the user and every control path bound to the action for that set.</summary>
        public static bool TryResolveAll(InputUser user, InputActionAsset actions, InputGlyphCatalog catalog, string actionIdOrName, out InputGlyphSet set, List<string> paths,
            IReadOnlyList<string> parts = null)
        {
            set = InputGlyphSet.None;
            paths.Clear();
            if (!user.valid || actions == null || catalog == null || string.IsNullOrEmpty(actionIdOrName))
                return false;

            var action = actions.FindAction(actionIdOrName);
            if (action == null || !TryGetFirstControl(action, out var control))
                return false;

            set = ControlGlyphs.TryGetOverride(out var forced) ? FirstGlyphSet(forced) : GetGlyphSet(user);
            GetControlPathsForGlyphSet(action, set, paths, control.path, parts);
            return paths.Count > 0;
        }

        /// <summary>Resolves the glyph set for the player and every control path bound to the action for that set.</summary>
        public static bool TryResolveAll(PlayerInput input, InputGlyphCatalog catalog, string actionIdOrName, out InputGlyphSet set, List<string> paths,
            IReadOnlyList<string> parts = null)
        {
            set = InputGlyphSet.None;
            paths.Clear();
            if (input == null || input.actions == null || catalog == null || string.IsNullOrEmpty(actionIdOrName))
                return false;

            var action = input.actions.FindAction(actionIdOrName);
            if (action == null || !TryGetFirstControl(action, out var control))
                return false;

            set = ControlGlyphs.TryGetOverride(out var forced) ? FirstGlyphSet(forced) : GetGlyphSet(input, control.device);
            GetControlPathsForGlyphSet(action, set, paths, control.path, parts);
            return paths.Count > 0;
        }

        /// <summary>
        /// Lower is preferred when only one control is shown: sticks, then buttons and letter keys, then the d-pad and
        /// arrow keys (so sticks beat the d-pad and WASD beats the arrows).
        /// </summary>
        public static int PrimaryRank(string entry)
        {
            if (entry.IndexOf("stick", StringComparison.OrdinalIgnoreCase) >= 0)
                return 0;
            if (entry.IndexOf("/dpad", StringComparison.OrdinalIgnoreCase) >= 0
                || entry.IndexOf("Arrow", StringComparison.OrdinalIgnoreCase) >= 0)
                return 2;
            return 1;
        }

        /// <summary>Stable sort by <see cref="PrimaryRank"/>, so the first entry is the primary control.</summary>
        public static void SortByPrimary(List<string> entries)
        {
            for (var i = 1; i < entries.Count; i++)
            {
                var item = entries[i];
                var rank = PrimaryRank(item);
                var j = i - 1;
                while (j >= 0 && PrimaryRank(entries[j]) > rank)
                {
                    entries[j + 1] = entries[j];
                    j--;
                }

                entries[j + 1] = item;
            }
        }

        private static readonly List<List<string>> PartPaths = new();

        private static bool IsDirectional(string path)
            => path.EndsWith("/dpad", StringComparison.OrdinalIgnoreCase)
               || path.EndsWith("Stick", StringComparison.OrdinalIgnoreCase);

        private static void AddFilteredComposite(IReadOnlyList<InputBinding> bindings, int compositeIndex, InputGlyphSet set,
            bool keyboard, IReadOnlyList<string> parts, List<string> results)
        {
            while (PartPaths.Count < parts.Count)
                PartPaths.Add(new List<string>());
            for (var p = 0; p < parts.Count; p++)
                PartPaths[p].Clear();

            for (var j = compositeIndex + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
            {
                var part = bindings[j];
                var p = IndexOfIgnoreCase(parts, part.name);
                if (p < 0 || string.IsNullOrEmpty(part.effectivePath)
                    || !TryNormalizePath(part.effectivePath, set, keyboard, out var partPath)
                    || ContainsIgnoreCase(PartPaths[p], partPath))
                    continue;
                PartPaths[p].Add(partPath);
            }

            for (var n = 0; ; n++)
            {
                Parts.Clear();
                var any = false;
                for (var p = 0; p < parts.Count; p++)
                {
                    if (n >= PartPaths[p].Count)
                        continue;
                    Parts.Add(PartPaths[p][n]);
                    any = true;
                }

                if (!any)
                    return;

                var entry = string.Join(GroupSeparator, Parts);
                if (!ContainsIgnoreCase(results, entry))
                    results.Add(entry);
            }
        }

        private static int IndexOfIgnoreCase(IReadOnlyList<string> list, string value)
        {
            for (var i = 0; i < list.Count; i++)
                if (string.Equals(list[i], value, StringComparison.OrdinalIgnoreCase))
                    return i;
            return -1;
        }

        private static bool TryGetFirstControl(InputAction action, out InputControl control)
        {
            foreach (var candidate in action.controls)
            {
                control = candidate;
                return true;
            }

            control = null;
            return false;
        }

        private static InputGlyphSet FirstGlyphSet(InputGlyphSet sets)
        {
            foreach (var set in InputGlyphSets.Enumerate(sets))
                return set;

            return InputGlyphSet.GenericGamepad;
        }

        /// <summary>First control path bound to the action for the glyph set, or the fallback.</summary>
        public static string GetControlPathForGlyphSet(InputAction action, InputGlyphSet set, string fallback = null)
        {
            var results = new List<string>(1);
            GetControlPathsForGlyphSet(action, set, results, fallback);
            return results.Count > 0 ? FirstSegment(results[0]) : null;
        }

        /// <summary>
        /// Fills <paramref name="results"/> with every control path (catalog-style, e.g. &lt;Gamepad&gt;/dpad/up) bound to the
        /// action that applies to the glyph set. Device-specific bindings only apply to their own set.
        /// <paramref name="parts"/> limits composites to the named parts (e.g. up, down); the n-th binding of each
        /// listed part then forms one entry (W|S, then upArrow|downArrow).
        /// </summary>
        public static void GetControlPathsForGlyphSet(InputAction action, InputGlyphSet set, List<string> results, string fallback = null,
            IReadOnlyList<string> parts = null)
        {
            results.Clear();
            var keyboard = set == InputGlyphSet.KeyboardMouse;

            var bindings = action.bindings;
            for (var i = 0; i < bindings.Count; i++)
            {
                var binding = bindings[i];
                if (binding.isPartOfComposite)
                    continue;

                string entry;
                if (binding.isComposite && parts != null && parts.Count > 0)
                {
                    AddFilteredComposite(bindings, i, set, keyboard, parts, results);
                    continue;
                }

                if (binding.isComposite)
                {
                    // Parts of one composite (e.g. 1D Axis W/S) form a single entry, positive part first.
                    Parts.Clear();
                    for (var j = i + 1; j < bindings.Count && bindings[j].isPartOfComposite; j++)
                    {
                        var part = bindings[j];
                        if (string.IsNullOrEmpty(part.effectivePath)
                            || !TryNormalizePath(part.effectivePath, set, keyboard, out var partPath)
                            || ContainsIgnoreCase(Parts, partPath))
                            continue;

                        if (string.Equals(part.name, "positive", StringComparison.OrdinalIgnoreCase))
                            Parts.Insert(0, partPath);
                        else
                            Parts.Add(partPath);
                    }

                    if (Parts.Count == 0)
                        continue;

                    entry = string.Join(GroupSeparator, Parts);
                }
                else
                {
                    var path = binding.effectivePath;
                    if (string.IsNullOrEmpty(path) || !TryNormalizePath(path, set, keyboard, out entry))
                        continue;

                    if (parts != null && parts.Count > 0 && IsDirectional(entry))
                    {
                        // A whole stick/d-pad binding shows just the requested directions.
                        Parts.Clear();
                        foreach (var name in parts)
                            Parts.Add(entry + "/" + name);
                        entry = string.Join(GroupSeparator, Parts);
                        if (!ContainsIgnoreCase(results, entry))
                            results.Add(entry);
                        continue;
                    }
                }

                if (!ContainsIgnoreCase(results, entry))
                    results.Add(entry);
            }

            SortByPrimary(results);
            if (results.Count > 0)
                return;

            foreach (var binding in action.bindings)
            {
                if (binding.effectivePath?.Contains("{Submit}", StringComparison.OrdinalIgnoreCase) == true)
                {
                    results.Add(keyboard ? "<Keyboard>/enter" : "<Gamepad>/buttonSouth");
                    return;
                }

                if (binding.effectivePath?.Contains("{Cancel}", StringComparison.OrdinalIgnoreCase) == true)
                {
                    results.Add(keyboard ? "<Keyboard>/escape" : "<Gamepad>/buttonEast");
                    return;
                }
            }

            if (!string.IsNullOrEmpty(fallback))
                results.Add(fallback);
        }

        private static bool TryNormalizePath(string path, InputGlyphSet set, bool keyboard, out string normalized)
        {
            normalized = null;
            if (keyboard)
            {
                if (!path.Contains(KeyboardPrefix, StringComparison.OrdinalIgnoreCase))
                    return false;

                normalized = path;
                return true;
            }

            if (path.Contains(GamepadPrefix, StringComparison.OrdinalIgnoreCase))
            {
                normalized = path;
                return true;
            }

            // Device-specific gamepad binding (e.g. <SwitchProControllerHID>/buttonNorth) only applies to its own set.
            var layout = InputControlPath.TryGetDeviceLayout(path);
            if (string.IsNullOrEmpty(layout) || !InputSystem.IsFirstLayoutBasedOnSecond(layout, "Gamepad"))
                return false;

            var deviceSet = GetGlyphSetForLayoutName(layout);
            var target = set == InputGlyphSet.GenericGamepad ? InputGlyphSet.Xbox : set;
            if (deviceSet != target)
                return false;

            var end = path.IndexOf('>');
            normalized = GamepadPrefix + (end >= 0 ? path.Substring(end + 1) : string.Empty);
            return true;
        }

        private static bool ContainsIgnoreCase(List<string> list, string value)
        {
            foreach (var item in list)
            {
                if (string.Equals(item, value, StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        public static InputGlyphSet GetGlyphSet(PlayerInput input)
        {
            if (input == null)
                return InputGlyphSet.GenericGamepad;

            if (input.currentControlScheme == "Keyboard&Mouse")
                return InputGlyphSet.KeyboardMouse;

            foreach (var device in input.devices)
                return GetGlyphSet(input, device);

            return InputGlyphSet.GenericGamepad;
        }

        private static InputGlyphSet GetGlyphSet(PlayerInput input, InputDevice device)
        {
            if (input.currentControlScheme == "Keyboard&Mouse")
                return InputGlyphSet.KeyboardMouse;

            return GetGlyphSet(device);
        }

        public static InputGlyphSet GetGlyphSet(InputUser user)
        {
            foreach (var device in user.pairedDevices)
                return GetGlyphSet(device);

            return InputGlyphSet.GenericGamepad;
        }

        public static InputGlyphSet GetGlyphSet(InputDevice device)
        {
            if (device is Keyboard or Mouse)
                return InputGlyphSet.KeyboardMouse;
            if (ButtonPromptStyle.GamepadOverride != InputGlyphSet.None && device is Gamepad)
                return ButtonPromptStyle.GamepadOverride;
            return DetectGlyphSet(device);
        }

        /// <summary>What <paramref name="device"/> really is, ignoring the Button prompts setting (for naming pads).</summary>
        public static InputGlyphSet DetectGlyphSet(InputDevice device)
        {
            if (device is Keyboard or Mouse)
                return InputGlyphSet.KeyboardMouse;

            var name = $"{device?.layout} {device?.description.product} {device?.description.manufacturer}";
            var set = GetGlyphSetForName(name);
            if (set != InputGlyphSet.None)
                return set;

            return device is Gamepad ? InputGlyphSet.Xbox : InputGlyphSet.GenericGamepad;
        }

        // A device-specific layout that derives from Gamepad but isn't recognised is treated as Xbox-style.
        private static InputGlyphSet GetGlyphSetForLayoutName(string layout)
        {
            var set = GetGlyphSetForName(layout);
            return set != InputGlyphSet.None ? set : InputGlyphSet.Xbox;
        }

        private static InputGlyphSet GetGlyphSetForName(string name)
        {
            name = name.ToLowerInvariant();
            if (name.Contains("steam deck"))
                return InputGlyphSet.SteamDeck;
            if (name.Contains("steam controller") || name.Contains("steamcontroller"))
                return InputGlyphSet.SteamController;
            if (name.Contains("switch 2"))
                return InputGlyphSet.Switch2;
            if (name.Contains("switch") || name.Contains("nintendo"))
                return InputGlyphSet.Switch;
            if (name.Contains("dualshock") || name.Contains("dualsense") || name.Contains("playstation"))
                return InputGlyphSet.PlayStation;

            return InputGlyphSet.None;
        }
    }
}
