using System;
using System.Collections.Generic;
using System.Reflection;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Settings
{
    public enum SettingKind
    {
        Slider,
        Toggle,
        Choice,
        DynamicChoice,
        Action,
    }

    /// <summary>One menu row: a settings field plus its widget attribute.</summary>
    public sealed class SettingEntry
    {
        public SettingEntry(FieldInfo field, SettingWidgetAttribute widget)
        {
            Field = field;
            Widget = widget;
            Kind = widget switch {
                SettingSliderAttribute => SettingKind.Slider,
                SettingToggleAttribute => SettingKind.Toggle,
                SettingDynamicChoiceAttribute => SettingKind.DynamicChoice,
                SettingActionAttribute => SettingKind.Action,
                _ => SettingKind.Choice,
            };
            RequiresConfirm = field.IsDefined(typeof(SettingRequiresConfirmAttribute), false);
        }

        public FieldInfo Field { get; }
        public SettingWidgetAttribute Widget { get; }
        public SettingKind Kind { get; }

        /// <summary>The menu asks the player to keep or revert a change (<see cref="SettingRequiresConfirmAttribute"/>).</summary>
        public bool RequiresConfirm { get; }

        /// <summary>The settings class this row belongs to.</summary>
        public Type Owner => Field.DeclaringType;
        public string Name => Field.Name;
        public string LabelKey => Widget.LabelKey;

        public object GetValue(object settings) => Field.GetValue(settings);

        public void SetValue(object settings, object value)
        {
            var type = Field.FieldType;
            Field.SetValue(settings, type.IsEnum ? Enum.ToObject(type, Convert.ToInt32(value)) : Convert.ChangeType(value, type));
        }

        /// <summary>Choice options: the attribute's keys, or the enum names when none were given.</summary>
        public int OptionCount => Widget is SettingChoiceAttribute c && c.OptionKeys.Length > 0
            ? c.OptionKeys.Length
            : Field.FieldType.IsEnum ? Enum.GetValues(Field.FieldType).Length : 0;
    }

    /// <summary>A menu category with its rows, in order.</summary>
    public sealed class SettingCategory
    {
        public SettingCategory(string labelKey, int order)
        {
            LabelKey = labelKey;
            Order = order;
        }

        public string LabelKey { get; }
        public int Order { get; }
        public List<SettingEntry> Entries { get; } = new();
    }

    /// <summary>
    /// Reads the settings-menu layout from a settings class: every public field with a widget attribute becomes a row
    /// in its <see cref="SettingCategoryAttribute"/> category. Built once per type and cached.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SettingsSchema
    {
        public const string UncategorisedKey = "Settings.Category.General";

        private static readonly Dictionary<(Type, SettingPlatform), IReadOnlyList<SettingCategory>> s_Cache = new();

        /// <summary>The menu layout for the running platform (<see cref="SettingPlatforms.Current"/>).</summary>
        public static IReadOnlyList<SettingCategory> For<T>() => For(typeof(T));

        public static IReadOnlyList<SettingCategory> For(Type type) => For(type, SettingPlatforms.Current);

        /// <summary>The menu layout as shown on <paramref name="platform"/>: rows limited to other platforms are left out, and so are categories left empty.</summary>
        public static IReadOnlyList<SettingCategory> For(Type type, SettingPlatform platform)
        {
            if (s_Cache.TryGetValue((type, platform), out var cached))
                return cached;

            var byKey = new Dictionary<string, SettingCategory>();
            var orderInType = new Dictionary<SettingEntry, int>();
            int index = 0;
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public)) {
                var widget = field.GetCustomAttribute<SettingWidgetAttribute>();
                if (widget == null || !SettingPlatforms.IsShown(field.GetCustomAttribute<SettingPlatformsAttribute>(), platform))
                    continue;
                var categoryAttribute = field.GetCustomAttribute<SettingCategoryAttribute>();
                string key = categoryAttribute?.LabelKey ?? UncategorisedKey;
                if (!byKey.TryGetValue(key, out var category)) {
                    category = new SettingCategory(key, categoryAttribute?.Order ?? int.MaxValue);
                    byKey.Add(key, category);
                }
                var entry = new SettingEntry(field, widget);
                orderInType[entry] = index++;
                category.Entries.Add(entry);
            }

            var categories = new List<SettingCategory>(byKey.Values);
            foreach (var category in categories)
                category.Entries.Sort((a, b) => a.Widget.Order != b.Widget.Order ? a.Widget.Order.CompareTo(b.Widget.Order) : orderInType[a].CompareTo(orderInType[b]));
            categories.Sort((a, b) => a.Order.CompareTo(b.Order));
            s_Cache[(type, platform)] = categories;
            return categories;
        }
    }
}
