using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;

namespace CQC.Settings.Editor
{
    /// <summary>One setting as the Settings Editor window edits it; turned back into a C# field by <see cref="SettingsSourceWriter"/>.</summary>
    [Serializable]
    public sealed class SettingSpec
    {
        public string Name = "NewSetting";
        public string TypeName = "float"; // float, int, bool, or a full enum type name
        public SettingKind Kind = SettingKind.Slider;
        public string LabelKey = "";
        public string CategoryKey = SettingsSchema.UncategorisedKey;
        public int CategoryOrder;
        public int Order;
        public float Min;
        public float Max = 1f;
        public float Step = 0.05f;
        public bool Percent;
        public string[] OptionKeys = Array.Empty<string>();
        public string DefaultLiteral = "0f";
        public string Tooltip = "";
        public bool ShownInMenu = true;
        public SettingPlatform Platforms = SettingPlatform.All;
        public bool RequiresConfirm;
        public string MaxLabelKey = "";
        public string ProviderId = "";
        public string ActionId = "";

        public static SettingSpec From(FieldInfo field, object defaults)
        {
            var spec = new SettingSpec {
                Name = field.Name,
                TypeName = TypeNameOf(field.FieldType),
                DefaultLiteral = Literal(field.GetValue(defaults), field.FieldType),
            };
            var widget = field.GetCustomAttribute<SettingWidgetAttribute>();
            var category = field.GetCustomAttribute<SettingCategoryAttribute>();
            spec.ShownInMenu = widget != null;
            spec.CategoryKey = category?.LabelKey ?? SettingsSchema.UncategorisedKey;
            spec.CategoryOrder = category?.Order ?? 0;
            spec.Platforms = field.GetCustomAttribute<SettingPlatformsAttribute>()?.Platforms ?? SettingPlatform.All;
            spec.RequiresConfirm = field.IsDefined(typeof(SettingRequiresConfirmAttribute), false);
            if (widget == null)
                return spec;
            spec.LabelKey = widget.LabelKey;
            spec.Order = widget.Order;
            switch (widget) {
                case SettingSliderAttribute s:
                    spec.Kind = SettingKind.Slider;
                    spec.Min = s.Min;
                    spec.Max = s.Max;
                    spec.Step = s.Step;
                    spec.Percent = s.Percent;
                    spec.MaxLabelKey = s.MaxLabelKey ?? "";
                    break;
                case SettingDynamicChoiceAttribute d:
                    spec.Kind = SettingKind.DynamicChoice;
                    spec.ProviderId = d.ProviderId;
                    break;
                case SettingActionAttribute a:
                    spec.Kind = SettingKind.Action;
                    spec.ActionId = a.ActionId;
                    break;
                case SettingToggleAttribute:
                    spec.Kind = SettingKind.Toggle;
                    break;
                case SettingChoiceAttribute c:
                    spec.Kind = SettingKind.Choice;
                    spec.OptionKeys = c.OptionKeys;
                    break;
            }
            return spec;
        }

        public static string TypeNameOf(Type type)
        {
            if (type == typeof(float)) return "float";
            if (type == typeof(int)) return "int";
            if (type == typeof(bool)) return "bool";
            if (type == typeof(string)) return "string";
            return "global::" + type.FullName?.Replace('+', '.');
        }

        public static string Literal(object value, Type type)
        {
            switch (value) {
                case float f: return f.ToString("R", CultureInfo.InvariantCulture) + "f";
                case int i: return i.ToString(CultureInfo.InvariantCulture);
                case bool b: return b ? "true" : "false";
                case string s: return "\"" + s.Replace("\"", "\\\"") + "\"";
                case Enum e: return TypeNameOf(type) + "." + e;
                default: return "default";
            }
        }
    }

    /// <summary>
    /// Rewrites a settings class's fields from a list of <see cref="SettingSpec"/> (grouped per category, in order),
    /// keeping everything outside the class body. Bumps <c>[SettingsDefinition(version)]</c> when asked.
    /// </summary>
    public static class SettingsSourceWriter
    {
        private const string BeginMarker = "// <generated-settings>";
        private const string EndMarker = "// </generated-settings>";

        /// <summary>Finds the .cs file declaring <paramref name="type"/>.</summary>
        public static string FindSource(Type type)
        {
            foreach (var guid in AssetDatabase.FindAssets("t:MonoScript", new[] { "Assets/Scripts" })) {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.EndsWith(".cs"))
                    continue;
                string text = File.ReadAllText(path);
                if (ClassDeclaration(type).IsMatch(text) && text.Contains("namespace " + type.Namespace) && text.Contains("[SettingsDefinition"))
                    return path;
            }
            return null;
        }

        // Whole-word match so "GameSettings" doesn't also hit "GameSettingsHub".
        private static System.Text.RegularExpressions.Regex ClassDeclaration(Type type) =>
            new(@"\bclass\s+" + System.Text.RegularExpressions.Regex.Escape(type.Name) + @"\b");

        public static void Write(Type type, IReadOnlyList<SettingSpec> specs, bool bumpVersion)
        {
            string path = FindSource(type) ?? throw new InvalidOperationException($"Couldn't find the source file for {type.FullName}.");
            string source = File.ReadAllText(path);

            int classAt = ClassDeclaration(type).Match(source).Index;
            int open = source.IndexOf('{', classAt);
            int close = MatchingBrace(source, open);
            string indent = IndentOf(source, classAt) + "    ";
            string body = BuildBody(specs, indent);
            source = source.Substring(0, open + 1) + "\n" + body + IndentOf(source, classAt) + source.Substring(close);

            if (bumpVersion) {
                int version = (type.GetCustomAttribute<SettingsDefinitionAttribute>()?.Version ?? 1) + 1;
                source = System.Text.RegularExpressions.Regex.Replace(source, @"\[SettingsDefinition(\(\d*\))?\]", $"[SettingsDefinition({version})]");
            }

            File.WriteAllText(path, source);
            AssetDatabase.ImportAsset(path);
        }

        private static string BuildBody(IReadOnlyList<SettingSpec> specs, string indent)
        {
            var sb = new StringBuilder();
            sb.Append(indent).AppendLine(BeginMarker + " Rewritten by CQC/Windows/Settings Editor. Hand edits are fine; keep the same attribute pattern.");
            var groups = specs.GroupBy(s => s.CategoryKey).OrderBy(g => g.Min(s => s.CategoryOrder)).ToList();
            bool first = true;
            foreach (var group in groups) {
                if (!first)
                    sb.AppendLine();
                first = false;
                sb.Append(indent).AppendLine("// " + group.Key);
                bool firstField = true;
                foreach (var spec in group.OrderBy(s => s.Order)) {
                    if (!firstField)
                        sb.AppendLine();
                    firstField = false;
                    AppendField(sb, spec, indent);
                }
            }
            sb.Append(indent).AppendLine(EndMarker);
            return sb.ToString();
        }

        private static void AppendField(StringBuilder sb, SettingSpec spec, string indent)
        {
            if (!string.IsNullOrWhiteSpace(spec.Tooltip))
                sb.Append(indent).AppendLine("/// <summary>" + spec.Tooltip.Trim() + "</summary>");
            if (spec.ShownInMenu) {
                sb.Append(indent).AppendLine($"[SettingCategory({Quote(spec.CategoryKey)}, {spec.CategoryOrder})]");
                if ((spec.Platforms & SettingPlatform.All) != SettingPlatform.All)
                    sb.Append(indent).AppendLine($"[SettingPlatforms({PlatformsLiteral(spec.Platforms)})]");
                if (spec.RequiresConfirm)
                    sb.Append(indent).AppendLine("[SettingRequiresConfirm]");
                string label = Quote(spec.LabelKey);
                switch (spec.Kind) {
                    case SettingKind.Slider:
                        string maxLabel = string.IsNullOrEmpty(spec.MaxLabelKey) ? "" : ", MaxLabelKey = " + Quote(spec.MaxLabelKey);
                        sb.Append(indent).AppendLine($"[SettingSlider({label}, {F(spec.Min)}, {F(spec.Max)}, {F(spec.Step)}, {spec.Order}, {(spec.Percent ? "true" : "false")}{maxLabel})]");
                        break;
                    case SettingKind.DynamicChoice:
                        sb.Append(indent).AppendLine($"[SettingDynamicChoice({label}, {Quote(spec.ProviderId)}, {spec.Order})]");
                        break;
                    case SettingKind.Action:
                        sb.Append(indent).AppendLine($"[SettingAction({label}, {Quote(spec.ActionId)}, {spec.Order})]");
                        break;
                    case SettingKind.Toggle:
                        sb.Append(indent).AppendLine($"[SettingToggle({label}, {spec.Order})]");
                        break;
                    default:
                        string options = string.Join("", spec.OptionKeys.Select(o => ", " + Quote(o)));
                        sb.Append(indent).AppendLine($"[SettingChoice({label}, {spec.Order}{options})]");
                        break;
                }
            }
            sb.Append(indent).AppendLine($"public {spec.TypeName} {spec.Name} = {spec.DefaultLiteral};");
        }

        private static string PlatformsLiteral(SettingPlatform platforms)
        {
            var names = Enum.GetValues(typeof(SettingPlatform)).Cast<SettingPlatform>()
                .Where(p => p != SettingPlatform.None && p != SettingPlatform.All && (platforms & p) != 0)
                .Select(p => "SettingPlatform." + p).ToList();
            return names.Count == 0 ? "SettingPlatform.None" : string.Join(" | ", names);
        }

        private static string F(float value) => value.ToString("R", CultureInfo.InvariantCulture) + "f";

        private static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";

        private static int MatchingBrace(string text, int open)
        {
            int depth = 0;
            for (int i = open; i < text.Length; i++) {
                if (text[i] == '{') depth++;
                else if (text[i] == '}' && --depth == 0) return i;
            }
            throw new InvalidOperationException("Unbalanced braces in the settings class.");
        }

        private static string IndentOf(string text, int index)
        {
            int lineStart = text.LastIndexOf('\n', index) + 1;
            int i = lineStart;
            while (i < text.Length && (text[i] == ' ' || text[i] == '\t'))
                i++;
            return text.Substring(lineStart, i - lineStart);
        }
    }
}
