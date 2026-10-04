using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Menu.MapSelect.Tests
{
    public class GameModeMapChoicesTests
    {
        private readonly List<Object> m_Created = new();

        [TearDown]
        public void TearDown()
        {
            foreach (var obj in m_Created)
                Object.DestroyImmediate(obj);
            m_Created.Clear();
        }

        [Test]
        public void GetMapChoices_GroupsVariantsByMapInInspectorOrder()
        {
            var (mapA, variantsA) = CreateMap("A", 3);
            var (mapB, variantsB) = CreateMap("B", 2);
            var mode = CreateMode((mapB, new[] { 1 }), (mapA, new[] { 2, 0 }));

            var choices = new List<MapChoice>();
            mode.GetMapChoices(choices);

            Assert.That(choices.Count, Is.EqualTo(2));
            Assert.That(choices[0].Map, Is.SameAs(mapB));
            Assert.That(choices[0].Variants, Is.EqualTo(new[] { variantsB[1] }));
            Assert.That(choices[1].Map, Is.SameAs(mapA));
            Assert.That(choices[1].Variants, Is.EqualTo(new[] { variantsA[2], variantsA[0] }));
        }

        [Test]
        public void GetMapChoices_MergesRepeatedMapEntriesWithoutDuplicates()
        {
            var (map, variants) = CreateMap("A", 2);
            var mode = CreateMode((map, new[] { 0 }), (map, new[] { 0, 1 }));

            var choices = new List<MapChoice>();
            mode.GetMapChoices(choices);

            Assert.That(choices.Count, Is.EqualTo(1));
            Assert.That(choices[0].Variants, Is.EqualTo(new[] { variants[0], variants[1] }));
        }

        [Test]
        public void GetMapChoices_SkipsNullMapsAndInvalidIndices()
        {
            var (valid, variants) = CreateMap("A", 1);
            var (allInvalid, _) = CreateMap("B", 1);
            var mode = CreateMode((null, new[] { 0 }), (allInvalid, new[] { -1, 5 }), (valid, new[] { 3, 0 }));

            var choices = new List<MapChoice>();
            mode.GetMapChoices(choices);

            Assert.That(choices.Count, Is.EqualTo(1));
            Assert.That(choices[0].Map, Is.SameAs(valid));
            Assert.That(choices[0].Variants, Is.EqualTo(new[] { variants[0] }));
        }

        [Test]
        public void GetMapChoices_ClearsPreviousResults()
        {
            var mode = CreateMode();
            var choices = new List<MapChoice> { new(null) };

            mode.GetMapChoices(choices);

            Assert.That(choices, Is.Empty);
        }

        private (Map, MapVariant[]) CreateMap(string name, int variantCount)
        {
            var map = Track(ScriptableObject.CreateInstance<Map>());
            map.name = name;
            var variants = new MapVariant[variantCount];
            var mapSo = new SerializedObject(map);
            var list = mapSo.FindProperty("variants");
            list.arraySize = variantCount;
            for (int i = 0; i < variantCount; i++) {
                variants[i] = Track(ScriptableObject.CreateInstance<MapVariant>());
                variants[i].name = $"{name}{i}";
                var variantSo = new SerializedObject(variants[i]);
                variantSo.FindProperty("map").objectReferenceValue = map;
                variantSo.ApplyModifiedPropertiesWithoutUndo();
                list.GetArrayElementAtIndex(i).objectReferenceValue = variants[i];
            }
            mapSo.ApplyModifiedPropertiesWithoutUndo();
            return (map, variants);
        }

        private GameModeDescription CreateMode(params (Map map, int[] indices)[] allowed)
        {
            var mode = Track(ScriptableObject.CreateInstance<GameModeDescription>());
            var so = new SerializedObject(mode);
            var list = so.FindProperty("allowedMaps");
            list.arraySize = allowed.Length;
            for (int i = 0; i < allowed.Length; i++) {
                var entry = list.GetArrayElementAtIndex(i);
                entry.FindPropertyRelative("map").objectReferenceValue = allowed[i].map;
                var indices = entry.FindPropertyRelative("selectedVariantIndices");
                indices.arraySize = allowed[i].indices.Length;
                for (int j = 0; j < allowed[i].indices.Length; j++)
                    indices.GetArrayElementAtIndex(j).intValue = allowed[i].indices[j];
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            return mode;
        }

        private T Track<T>(T obj) where T : Object
        {
            m_Created.Add(obj);
            return obj;
        }
    }
}
