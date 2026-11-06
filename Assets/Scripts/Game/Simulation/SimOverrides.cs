using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using UnityEngine;
using Object = UnityEngine.Object;

namespace CQC.Game.Simulation
{
    /// <summary>
    /// Applies <see cref="SimOverride"/>s to assets in memory by reflection and puts the old values back. Works in a
    /// player as well as the Editor; nothing is saved. Paths are serialized field names joined by dots, with [i] for
    /// list/array elements; structs on the way are copied back.
    /// </summary>
    public sealed class SimOverrides
    {
        private readonly List<(Object target, string field, object old)> m_Applied = new();

        public bool IsEmpty => m_Applied.Count == 0;

        /// <summary>Applies every override, throwing with a readable message if one can't be.</summary>
        public void Apply(IReadOnlyList<SimOverride> overrides)
        {
            foreach (var o in overrides)
            {
                object old = Get(o.Target, o.Field);
                Set(o.Target, o.Field, o.Value);
                m_Applied.Add((o.Target, o.Field, old));
            }
        }

        /// <summary>Puts everything back, newest first.</summary>
        public void Restore()
        {
            for (int i = m_Applied.Count - 1; i >= 0; i--)
            {
                var (target, field, old) = m_Applied[i];
                if (target != null)
                    SetValue(target, field, old);
            }
            m_Applied.Clear();
        }

        public static object Get(Object target, string path)
        {
            object current = target;
            foreach (var step in Parse(path))
                current = Read(current, step, path);
            return current;
        }

        public static void Set(Object target, string path, string text)
        {
            var type = Get(target, path)?.GetType() ?? FieldTypeAt(target, path);
            SetValue(target, path, Convert(text, type, path));
        }

        private static void SetValue(Object target, string path, object value)
        {
            var steps = Parse(path);
            // Walk down remembering every container so value types can be written back up the chain.
            var containers = new object[steps.Count];
            object current = target;
            for (int i = 0; i < steps.Count - 1; i++)
            {
                containers[i] = current;
                current = Read(current, steps[i], path);
            }
            containers[steps.Count - 1] = current;

            object child = value;
            for (int i = steps.Count - 1; i >= 0; i--)
            {
                Write(containers[i], steps[i], child, path);
                child = containers[i];
                if (child == null || !child.GetType().IsValueType)
                    break;
            }
        }

        private readonly struct Step
        {
            public readonly string Field;
            public readonly int Index;

            public Step(string field, int index)
            {
                Field = field;
                Index = index;
            }
        }

        private static List<Step> Parse(string path)
        {
            var steps = new List<Step>();
            foreach (var part in path.Split('.'))
            {
                int bracket = part.IndexOf('[');
                if (bracket < 0)
                {
                    steps.Add(new Step(part, -1));
                    continue;
                }
                string name = part.Substring(0, bracket);
                int index = int.Parse(part.Substring(bracket + 1, part.IndexOf(']') - bracket - 1), CultureInfo.InvariantCulture);
                steps.Add(new Step(name, -1));
                steps.Add(new Step(null, index));
            }
            return steps;
        }

        private static object Read(object owner, Step step, string path)
        {
            if (owner == null)
                throw new InvalidOperationException($"Override '{path}': hit null before '{step.Field}'.");
            if (step.Field == null)
                return ((IList)owner)[step.Index];
            return FindField(owner.GetType(), step.Field, path).GetValue(owner);
        }

        private static void Write(object owner, Step step, object value, string path)
        {
            if (step.Field == null)
                ((IList)owner)[step.Index] = value;
            else
                FindField(owner.GetType(), step.Field, path).SetValue(owner, value);
        }

        private static Type FieldTypeAt(Object target, string path)
        {
            var steps = Parse(path);
            object owner = target;
            for (int i = 0; i < steps.Count - 1; i++)
                owner = Read(owner, steps[i], path);
            var last = steps[^1];
            return last.Field == null ? owner.GetType().GetElementType() ?? typeof(object)
                : FindField(owner.GetType(), last.Field, path).FieldType;
        }

        private static FieldInfo FindField(Type type, string name, string path)
        {
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
            for (var t = type; t != null; t = t.BaseType)
            {
                var field = t.GetField(name, flags) ?? t.GetField($"<{name}>k__BackingField", flags);
                if (field != null)
                    return field;
            }
            throw new InvalidOperationException($"Override '{path}': {type.Name} has no field '{name}'.");
        }

        private static object Convert(string text, Type type, string path)
        {
            var inv = CultureInfo.InvariantCulture;
            try
            {
                if (type == typeof(float)) return float.Parse(text, inv);
                if (type == typeof(int)) return int.Parse(text, inv);
                if (type == typeof(bool)) return bool.Parse(text);
                if (type == typeof(double)) return double.Parse(text, inv);
                if (type == typeof(string)) return text;
                if (type.IsEnum) return Enum.Parse(type, text, true);
                if (type == typeof(Vector2))
                {
                    var p = text.Split(',');
                    return new Vector2(float.Parse(p[0], inv), float.Parse(p[1], inv));
                }
            }
            catch (Exception e) when (e is FormatException or OverflowException or ArgumentException or IndexOutOfRangeException)
            {
                throw new InvalidOperationException($"Override '{path}': can't read '{text}' as {type.Name}.");
            }
            throw new InvalidOperationException($"Override '{path}': {type.Name} fields aren't supported (number, bool, enum, string, Vector2).");
        }
    }
}
