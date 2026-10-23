using System;
using System.Collections.Generic;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using CQC.Game.AI.Utility.Attributes;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Editor.Authoring;
using CQC.Game.AI.Utility.Definitions;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// A setting that depends on the agent's difficulty. Wire Value into any setting port (Weight, Cooldown, a Value
    /// node's field…) and pick its type on the Value port. Add only the difficulties that differ under Overrides (Graph
    /// Inspector); each gets a port, and every other difficulty uses Default. The graph is compiled once per listed
    /// difficulty and the agent picks the matching copy, so this costs nothing per tick.
    /// </summary>
    [Serializable]
    [UseWithGraph(typeof(UtilityAIGraph))]
    [Node("", UtilityAIGraphStyles.DifficultyIcon, "By Difficulty")]
    [NoAutoStaticsCleanup] // Editor-only cache of port types.
    public sealed class ByDifficultyNode : Node
    {
        public const string OverridesOption = "Overrides";
        public const string DefaultPort = "Default";
        private const string OverridePrefix = "difficulty_";

        private static Type[] s_SettingTypes;

        /// <summary>The difficulties that have their own value, in order (may contain nulls and repeats while editing).</summary>
        public IReadOnlyList<UtilityDifficulty> Overrides =>
            GraphValues.ReadOption<UtilityDifficulty[]>(this, OverridesOption, null) ?? Array.Empty<UtilityDifficulty>();

        /// <summary>The port whose value is used at <paramref name="difficulty"/>: its override, or Default.</summary>
        public IPort PortFor(UtilityDifficulty difficulty) =>
            (difficulty != null ? GetInputPortByName(OverridePortName(difficulty)) : null) ?? GetInputPortByName(DefaultPort);

        /// <summary>Override ports are named after the difficulty asset's GUID, so renaming the asset keeps the value.</summary>
        public static string OverridePortName(UtilityDifficulty difficulty) =>
            OverridePrefix + (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(difficulty, out string guid, out long _) ? guid : difficulty.name);

        protected override void OnDefineOptions(IOptionDefinitionContext context)
        {
            context.AddOption<UtilityDifficulty[]>(OverridesOption).ShowInInspectorOnly()
                .WithTooltip("Difficulties whose value differs from Default. Each one gets its own port.").Build();
        }

        protected override void OnDefinePorts(IPortDefinitionContext context)
        {
            DefaultColor = UtilityAIGraphStyles.Difficulty;
            Tooltip = "Picks a value by the agent's difficulty. Unlisted difficulties use Default. Add difficulties under " +
                      "Overrides in the Graph Inspector; pick the type on the Value port.";

            // Ports added while editing Overrides start as the type already picked, not the first in the list.
            Type[] types = SettingTypes(GetOutputPortByName(TypedNode.OutputPort)?.DataType);
            var added = new HashSet<string>();
            foreach (UtilityDifficulty difficulty in Overrides)
            {
                if (difficulty == null || !added.Add(OverridePortName(difficulty)))
                    continue;
                context.AddInputPort(OverridePortName(difficulty)).WithDisplayName(difficulty.name).WithDataTypes(types)
                    .WithTooltip($"Used when the agent's difficulty is {difficulty.name}.").Build();
            }
            context.AddInputPort(DefaultPort).WithDataTypes(types)
                .WithTooltip("Used for every difficulty not listed above.").Build();
            context.AddOutputPort(TypedNode.OutputPort).WithDisplayName("Value").WithDataTypes(types)
                .WithCapacity(PortCapacity.Multi).Build();
        }

        protected override void OnPortDataTypeChanged(IPort port, Type previousType, Type newType)
        {
            if (port.Name == TypedNode.OutputPort)
                SyncTypes();
        }

        /// <summary>Gives every input the Value port's type and shows it in the subtitle, e.g. "Float".</summary>
        public void SyncTypes()
        {
            Type type = GetOutputPortByName(TypedNode.OutputPort)?.DataType;
            if (type == null)
                return;
            foreach (IPort input in GetInputPorts())
            {
                if (input.DataType != type)
                    input.TrySetDataType(type);
            }
            string subtitle = TypeName(type);
            if (Subtitle != subtitle)
                Subtitle = subtitle;
        }

        private static string TypeName(Type type) =>
            type == typeof(float) ? "Float" : type == typeof(int) ? "Integer" : type == typeof(bool) ? "Boolean" :
            ObjectNames.NicifyVariableName(type.Name);

        /// <summary>
        /// Every type a setting port can have: the built-in ports (numbers, Action, Brain Id) plus the serialized fields
        /// of every Utility, Value, Precondition and Targets class. <paramref name="first"/> is listed first.
        /// </summary>
        private static Type[] SettingTypes(Type first)
        {
            if (s_SettingTypes == null)
            {
                var types = new List<Type> { typeof(float), typeof(int), typeof(bool), typeof(UtilityActionId), typeof(UtilityBrainId) };
                AddFieldTypes<UtilityAttribute>(types);
                AddFieldTypes<UtilityValueProviderAttribute>(types);
                AddFieldTypes<UtilityPreconditionAttribute>(types);
                AddFieldTypes<UtilityTargetSourceAttribute>(types);
                s_SettingTypes = types.ToArray();
            }

            int index = first != null ? Array.IndexOf(s_SettingTypes, first) : -1;
            if (index <= 0)
                return s_SettingTypes;
            var ordered = new List<Type>(s_SettingTypes);
            ordered.RemoveAt(index);
            ordered.Insert(0, first);
            return ordered.ToArray();
        }

        private static void AddFieldTypes<T>(List<Type> types) where T : Attribute
        {
            foreach (Type type in TypeCache.GetTypesWithAttribute<T>())
            {
                foreach (var field in GraphValues.SerializedFields(type))
                {
                    if (!types.Contains(field.FieldType))
                        types.Add(field.FieldType);
                }
            }
        }
    }
}
