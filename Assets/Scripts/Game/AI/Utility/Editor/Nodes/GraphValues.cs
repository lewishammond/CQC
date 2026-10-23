using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Unity.GraphToolkit.Editor;
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// Reads node port values (inline value, or a wired constant/variable) and maps a runtime type's serialized fields
    /// to input ports so provider/precondition/utility settings are edited on the node.
    /// </summary>
    [NoAutoStaticsCleanup] // Editor-only reflection caches.
    public static class GraphValues
    {
        private static readonly Dictionary<Type, FieldInfo[]> s_Fields = new();
        private static readonly Dictionary<string, Type> s_Types = new();
        private static readonly MethodInfo s_ReadGeneric = typeof(GraphValues)
            .GetMethods(BindingFlags.Public | BindingFlags.Static)
            .First(m => m.Name == nameof(Read) && m.IsGenericMethodDefinition);

        private const int MaxByDifficultyChain = 16;
        private static int s_ByDifficultyDepth;

        /// <summary>The difficulty being compiled: By Difficulty nodes give their value for it (Default when null).</summary>
        public static UtilityDifficulty Difficulty { get; set; }

        public static T Read<T>(IPort port, T fallback)
        {
            if (port == null)
                return fallback;

            if (port.IsConnected)
            {
                INode source = port.FirstConnectedPort?.GetNode();
                if (source is ByDifficultyNode byDifficulty)
                    return ReadByDifficulty(byDifficulty, fallback);
                if (source is IConstantNode constant && constant.TryGetValue(out T constantValue))
                    return constantValue;
                if (source is IVariableNode variableNode && variableNode.Variable != null &&
                    variableNode.Variable.TryGetDefaultValue(out T variableValue))
                    return variableValue;
                return fallback;
            }

            return port.TryGetValue(out T value) ? value : fallback;
        }

        // The chain limit stops By Difficulty nodes wired into each other in a loop.
        private static T ReadByDifficulty<T>(ByDifficultyNode node, T fallback)
        {
            if (s_ByDifficultyDepth >= MaxByDifficultyChain)
                return fallback;
            s_ByDifficultyDepth++;
            try
            {
                return Read(node.PortFor(Difficulty), fallback);
            }
            finally
            {
                s_ByDifficultyDepth--;
            }
        }

        public static object Read(IPort port, Type type, object fallback) =>
            s_ReadGeneric.MakeGenericMethod(type).Invoke(null, new[] { port, fallback });

        public static T ReadOption<T>(Node node, string name, T fallback)
        {
            INodeOption option = node.GetNodeOptionByName(name);
            return option != null && option.TryGetValue(out T value) ? value : fallback;
        }

        /// <summary>Resolves an assembly-qualified type name; null if it no longer exists.</summary>
        public static Type ResolveType(string assemblyQualifiedName)
        {
            if (string.IsNullOrEmpty(assemblyQualifiedName))
                return null;
            if (!s_Types.TryGetValue(assemblyQualifiedName, out Type type))
            {
                type = Type.GetType(assemblyQualifiedName, false);
                s_Types[assemblyQualifiedName] = type;
            }
            return type;
        }

        /// <summary>Fields Unity would serialize (public or [SerializeField]), base class first. [SerializeReference] and [HideInInspector] are skipped.</summary>
        public static FieldInfo[] SerializedFields(Type type)
        {
            if (type == null)
                return Array.Empty<FieldInfo>();
            if (s_Fields.TryGetValue(type, out FieldInfo[] cached))
                return cached;

            var chain = new List<Type>();
            for (Type t = type; t != null && t != typeof(object); t = t.BaseType)
                chain.Insert(0, t);

            var fields = new List<FieldInfo>();
            foreach (Type t in chain)
            {
                foreach (FieldInfo field in t.GetFields(BindingFlags.Instance | BindingFlags.Public |
                                                        BindingFlags.NonPublic | BindingFlags.DeclaredOnly))
                {
                    if (field.IsNotSerialized || field.IsInitOnly || field.IsDefined(typeof(SerializeReference), true) ||
                        field.IsDefined(typeof(HideInInspector), true))
                        continue;
                    if (!field.IsPublic && !field.IsDefined(typeof(SerializeField), true))
                        continue;
                    fields.Add(field);
                }
            }

            cached = fields.ToArray();
            s_Fields[type] = cached;
            return cached;
        }

        /// <summary>Adds one input port per serialized field of <paramref name="type"/>, defaulting to a fresh instance's values.</summary>
        public static void DefineFieldPorts(Node.IPortDefinitionContext context, Type type, string prefix)
        {
            if (type == null)
                return;

            object defaults = CreateInstance(type);
            foreach (FieldInfo field in SerializedFields(type))
            {
                var tooltip = field.GetCustomAttribute<TooltipAttribute>();
                var builder = context.AddInputPort(prefix + field.Name)
                    .WithDataType(field.FieldType)
                    .WithDisplayName(ObjectNames.NicifyVariableName(field.Name));
                if (tooltip != null)
                    builder = builder.WithTooltip(tooltip.tooltip);
                object value = defaults != null ? field.GetValue(defaults) : null;
                if (value != null && !(value is UnityEngine.Object))
                    builder = builder.WithDefaultValue(value);
                builder.Build();
            }
        }

        /// <summary>Creates <paramref name="type"/> and fills its serialized fields from the node's ports.</summary>
        public static object CreateFromPorts(Node node, Type type, string prefix)
        {
            object instance = CreateInstance(type);
            if (instance == null)
                return null;

            foreach (FieldInfo field in SerializedFields(type))
            {
                IPort port = node.GetInputPortByName(prefix + field.Name);
                if (port == null)
                    continue;
                object value = Read(port, field.FieldType, field.GetValue(instance));
                field.SetValue(instance, value);
            }
            return instance;
        }

        public static object CreateInstance(Type type)
        {
            if (type == null || type.IsAbstract || type.GetConstructor(Type.EmptyTypes) == null)
                return null;
            return Activator.CreateInstance(type);
        }
    }
}
