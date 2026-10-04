using System.Collections.Generic;
using CQC.Game.GameModes;
using CQC.Game.Maps;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Menu.MapSelect.Tests
{
    public class RandomMapPickerTests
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
        public void Pick_AlwaysReturnsAnAllowedVariant()
        {
            var choices = new List<MapChoice> { CreateChoice(3), CreateChoice(1), CreateChoice(2) };
            var allowed = new HashSet<MapVariant>();
            foreach (var choice in choices)
                allowed.UnionWith(choice.Variants);

            var random = new System.Random(1234);
            for (int i = 0; i < 200; i++)
                Assert.That(allowed.Contains(RandomMapPicker.Pick(choices, random)), Is.True);
        }

        [Test]
        public void Pick_EventuallyPicksEveryMap()
        {
            var choices = new List<MapChoice> { CreateChoice(2), CreateChoice(1), CreateChoice(4) };
            var picked = new HashSet<MapChoice>();

            var random = new System.Random(42);
            for (int i = 0; i < 200; i++) {
                var variant = RandomMapPicker.Pick(choices, random);
                picked.Add(choices.Find(choice => choice.Variants.Contains(variant)));
            }

            Assert.That(picked.Count, Is.EqualTo(choices.Count));
        }

        [Test]
        public void Pick_NeverPicksALockedMap()
        {
            var locked = CreateChoice(3);
            var unlocked = CreateChoice(2);
            var choices = new List<MapChoice> { locked, unlocked };

            var random = new System.Random(99);
            for (int i = 0; i < 200; i++) {
                var variant = RandomMapPicker.Pick(choices, random, map => map != locked.Map);
                Assert.That(unlocked.Variants, Does.Contain(variant));
            }
        }

        [Test]
        public void Pick_ReturnsNullWhenEveryMapIsLocked()
        {
            var choices = new List<MapChoice> { CreateChoice(2), CreateChoice(1) };

            Assert.That(RandomMapPicker.Pick(choices, new System.Random(3), _ => false), Is.Null);
        }

        [Test]
        public void Pick_RespectsEachMapsReleaseFlagsInThisBuild()
        {
            var demoOnly = CreateChoice(2);
            var fullOnly = CreateChoice(2);
            SetRelease(demoOnly.Map, CQC.Game.Release.ReleaseFlags.Demo);
            SetRelease(fullOnly.Map, CQC.Game.Release.ReleaseFlags.FullGame);
            var choices = new List<MapChoice> { demoOnly, fullOnly };
            var expected = CQC.Game.Release.CurrentRelease.Flags == CQC.Game.Release.ReleaseFlags.Demo ? demoOnly : fullOnly;

            Assert.That(RandomMapPicker.CountPickable(choices), Is.EqualTo(1));
            var random = new System.Random(5);
            for (int i = 0; i < 50; i++)
                Assert.That(expected.Variants, Does.Contain(RandomMapPicker.Pick(choices, random)));
        }

        private static void SetRelease(Map map, CQC.Game.Release.ReleaseFlags flags)
        {
            var so = new UnityEditor.SerializedObject(map);
            so.FindProperty("inRelease").intValue = (int)flags;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        [Test]
        public void Pick_SkipsMapsWithNoVariants()
        {
            var empty = CreateChoice(0);
            var only = CreateChoice(1);
            var choices = new List<MapChoice> { empty, only };

            var random = new System.Random(7);
            for (int i = 0; i < 50; i++)
                Assert.That(RandomMapPicker.Pick(choices, random), Is.SameAs(only.Variants[0]));
        }

        [Test]
        public void Pick_ReturnsNullWhenNothingIsPlayable()
        {
            var random = new System.Random(0);

            Assert.That(RandomMapPicker.Pick(new List<MapChoice>(), random), Is.Null);
            Assert.That(RandomMapPicker.Pick(new List<MapChoice> { CreateChoice(0) }, random), Is.Null);
            Assert.That(RandomMapPicker.Pick(null, random), Is.Null);
        }

        private MapChoice CreateChoice(int variantCount)
        {
            var map = ScriptableObject.CreateInstance<Map>();
            m_Created.Add(map);
            var choice = new MapChoice(map);
            for (int i = 0; i < variantCount; i++) {
                var variant = ScriptableObject.CreateInstance<MapVariant>();
                m_Created.Add(variant);
                choice.Variants.Add(variant);
            }
            return choice;
        }
    }
}
