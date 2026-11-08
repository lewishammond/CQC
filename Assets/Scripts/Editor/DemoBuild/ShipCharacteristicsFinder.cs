using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace CQC.Editor.DemoBuild
{
    /// <summary>
    /// Finds the ScriptableObject profiles (movement, health, weapons, ...) a ship prefab's components reference,
    /// so the database can edit them without knowing their types.
    /// </summary>
    public static class ShipCharacteristicsFinder
    {
        public readonly struct Entry
        {
            public readonly ScriptableObject Asset;
            public readonly string Source;

            public Entry(ScriptableObject asset, string source)
            {
                Asset = asset;
                Source = source;
            }
        }

        private const string GameAssemblyPrefix = "CQC";

        /// <summary>Weapon / shooting, movement and health profiles only.</summary>
        public static List<Entry> FindCore(GameObject prefab)
        {
            var entries = Find(prefab);
            entries.RemoveAll(entry => !IsCore(entry.Asset.GetType()));
            return entries;
        }

        private static bool IsCore(System.Type type) =>
            type.Namespace?.Contains(".Weapons") == true
            || type.Name is "ShipMovementProfile" or "ShipDamageProfile";

        /// <summary>One entry per distinct asset, labelled "Component › Field" of its first reference.</summary>
        public static List<Entry> Find(GameObject prefab)
        {
            var entries = new List<Entry>();
            if (prefab == null)
                return entries;

            var seen = new HashSet<ScriptableObject>();
            foreach (var component in prefab.GetComponentsInChildren<Component>(true))
            {
                if (component == null)
                    continue;

                using var serialized = new SerializedObject(component);
                var property = serialized.GetIterator();
                for (var enterChildren = true; property.NextVisible(enterChildren); enterChildren = true)
                {
                    if (property.propertyType != SerializedPropertyType.ObjectReference
                        || property.objectReferenceValue is not ScriptableObject asset
                        || !asset.GetType().Assembly.GetName().Name.StartsWith(GameAssemblyPrefix)
                        || !seen.Add(asset))
                        continue;

                    entries.Add(new Entry(asset, $"{component.GetType().Name} › {property.displayName}"));
                }
            }

            return entries;
        }
    }
}
