using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using CQC.Game.Ship;
using CQC.Game.Ship.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.AI.Editor
{
    /// <summary>A field of an input or action that shows up on its graph node.</summary>
    internal sealed class BotFieldInfo
    {
        public FieldInfo Field;
        public string Name;
        public string DisplayName;
        public string Tooltip;
        /// <summary>BotParam fields become wireable number ports; everything else is an option on the node.</summary>
        public bool IsPort;
        /// <summary>The option's type in the graph (ShipButton fields are shown as a button name).</summary>
        public Type OptionType;
        public object DefaultValue;
    }

    /// <summary>An input or action class found by its attribute.</summary>
    internal sealed class BotTypeInfo
    {
        public string Id;
        public Type Type;
        public string Title;
        public string Category;
        public string Description;
        public bool IsAction;
        public BotChannel Channel;
        public TargetKind Targets;
        public InputScope Scope;
        public BotFieldInfo[] Fields;

        public IEnumerable<BotFieldInfo> Ports => Fields.Where(f => f.IsPort);
        public IEnumerable<BotFieldInfo> Options => Fields.Where(f => !f.IsPort);

        /// <summary>Menu path, e.g. "Me/My Health".</summary>
        public string MenuPath => IsAction ? $"{Channel}/{Title}" : $"{Category}/{Title}";

        public object CreateInstance() => Activator.CreateInstance(Type);
    }

    /// <summary>
    /// Every <see cref="BotInputAttribute"/> and <see cref="BotActionAttribute"/> class in the project. Adding a class
    /// with one of those attributes is all it takes for it to appear in the brain graph.
    /// </summary>
    internal static class BotTypeLibrary
    {
        public const string CustomDependencyName = "BotBrain/TypeLibrary";

        // Editor caches, rebuilt after every script compile; fine to keep across play sessions.
        [NoAutoStaticsCleanup] private static Dictionary<string, BotTypeInfo> s_ById;
        [NoAutoStaticsCleanup] private static List<BotTypeInfo> s_Inputs;
        [NoAutoStaticsCleanup] private static List<BotTypeInfo> s_Actions;

        public static IReadOnlyList<BotTypeInfo> Inputs
        {
            get
            {
                EnsureBuilt();
                return s_Inputs;
            }
        }

        public static IReadOnlyList<BotTypeInfo> Actions
        {
            get
            {
                EnsureBuilt();
                return s_Actions;
            }
        }

        public static bool TryGet(string id, out BotTypeInfo info)
        {
            EnsureBuilt();
            info = null;
            return !string.IsNullOrEmpty(id) && s_ById.TryGetValue(id, out info);
        }

        /// <summary>Changes whenever an input or action (or one of its fields) is added, removed or renamed.</summary>
        public static Hash128 ComputeHash()
        {
            EnsureBuilt();
            var text = new StringBuilder();
            foreach (var info in s_ById.Values.OrderBy(i => i.Id, StringComparer.Ordinal)) {
                text.Append(info.Id).Append('=').Append(info.Type.AssemblyQualifiedName).Append(';');
                foreach (var field in info.Fields)
                    text.Append(field.Name).Append(':').Append(field.Field.FieldType.Name).Append(',');
                text.Append('\n');
            }
            return Hash128.Compute(text.ToString());
        }

        [InitializeOnLoadMethod]
        private static void RegisterDependency()
        {
            s_ById = null;
            AssetDatabase.RegisterCustomDependency(CustomDependencyName, ComputeHash());
        }

        private static void EnsureBuilt()
        {
            if (s_ById != null)
                return;
            s_ById = new Dictionary<string, BotTypeInfo>(StringComparer.Ordinal);
            s_Inputs = new List<BotTypeInfo>();
            s_Actions = new List<BotTypeInfo>();

            foreach (var type in TypeCache.GetTypesWithAttribute<BotInputAttribute>()) {
                if (!Usable(type, typeof(BotInput)))
                    continue;
                var attribute = type.GetCustomAttribute<BotInputAttribute>();
                Add(new BotTypeInfo {
                    Id = attribute.Id,
                    Type = type,
                    Title = attribute.Title,
                    Category = string.IsNullOrEmpty(attribute.Category) ? "Other" : attribute.Category,
                    Description = attribute.Description,
                    Scope = attribute.Scope,
                }, s_Inputs);
            }

            foreach (var type in TypeCache.GetTypesWithAttribute<BotActionAttribute>()) {
                if (!Usable(type, typeof(BotAction)))
                    continue;
                var attribute = type.GetCustomAttribute<BotActionAttribute>();
                Add(new BotTypeInfo {
                    Id = attribute.Id,
                    Type = type,
                    Title = attribute.Title,
                    Category = attribute.Channel.ToString(),
                    Description = attribute.Description,
                    IsAction = true,
                    Channel = attribute.Channel,
                    Targets = attribute.Targets,
                }, s_Actions);
            }

            s_Inputs.Sort((a, b) => string.CompareOrdinal(a.MenuPath, b.MenuPath));
            s_Actions.Sort((a, b) => a.Channel != b.Channel ? a.Channel.CompareTo(b.Channel) : string.CompareOrdinal(a.Title, b.Title));
        }

        private static bool Usable(Type type, Type baseType)
        {
            if (type.IsAbstract || !baseType.IsAssignableFrom(type) || type.GetConstructor(Type.EmptyTypes) == null) {
                Debug.LogWarning($"{type.FullName} has a bot attribute but isn't a concrete {baseType.Name} with a parameterless constructor; it won't show up in brain graphs.");
                return false;
            }
            return true;
        }

        private static void Add(BotTypeInfo info, List<BotTypeInfo> list)
        {
            if (string.IsNullOrEmpty(info.Id)) {
                Debug.LogWarning($"{info.Type.FullName} has an empty bot id; it won't show up in brain graphs.");
                return;
            }
            if (s_ById.TryGetValue(info.Id, out var existing)) {
                Debug.LogWarning($"Bot id '{info.Id}' is used by both {existing.Type.FullName} and {info.Type.FullName}; ignoring the second.");
                return;
            }
            info.Fields = DescribeFields(info.Type);
            s_ById.Add(info.Id, info);
            list.Add(info);
        }

        private static BotFieldInfo[] DescribeFields(Type type)
        {
            object prototype = Activator.CreateInstance(type);
            var fields = new List<BotFieldInfo>();
            foreach (var field in type.GetFields(BindingFlags.Instance | BindingFlags.Public)) {
                if (field.IsInitOnly || field.IsDefined(typeof(NonSerializedAttribute)) || field.IsDefined(typeof(HideInInspector)))
                    continue;
                var info = new BotFieldInfo {
                    Field = field,
                    Name = field.Name,
                    DisplayName = ObjectNames.NicifyVariableName(field.Name),
                    Tooltip = field.GetCustomAttribute<TooltipAttribute>()?.tooltip ?? string.Empty,
                    DefaultValue = field.GetValue(prototype),
                };
                var fieldType = field.FieldType;
                if (fieldType == typeof(BotParam)) {
                    info.IsPort = true;
                    info.DefaultValue = ((BotParam)info.DefaultValue).Value;
                } else if (fieldType == typeof(ShipButton)) {
                    info.OptionType = typeof(string);
                    info.DefaultValue = ShipButtonNames.NameOf((ShipButton)info.DefaultValue);
                } else if (fieldType == typeof(float) || fieldType == typeof(int) || fieldType == typeof(bool) ||
                           fieldType == typeof(string) || fieldType.IsEnum) {
                    info.OptionType = fieldType;
                    info.DefaultValue ??= fieldType == typeof(string) ? string.Empty : null;
                } else {
                    continue;
                }
                fields.Add(info);
            }
            return fields.ToArray();
        }
    }
}
