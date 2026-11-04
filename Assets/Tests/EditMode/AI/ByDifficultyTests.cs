using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using CQC.Game.AI.Utility.Difficulty;

namespace CQC.Game.AI.Utility.Tests
{
    public sealed class ByDifficultyTests
    {
        private UtilityDifficulty m_Easy, m_Hard, m_Normal;

        [SetUp]
        public void SetUp()
        {
            m_Easy = ScriptableObject.CreateInstance<UtilityDifficulty>();
            m_Hard = ScriptableObject.CreateInstance<UtilityDifficulty>();
            m_Normal = ScriptableObject.CreateInstance<UtilityDifficulty>();
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Easy);
            Object.DestroyImmediate(m_Hard);
            Object.DestroyImmediate(m_Normal);
        }

        [Test]
        public void Get_ReturnsOverrideForListedDifficulty()
        {
            ByDifficulty<float> value = WithOverrides(1f, (m_Easy, 2f), (m_Hard, 3f));
            Assert.That(value.Get(m_Easy), Is.EqualTo(2f));
            Assert.That(value.Get(m_Hard), Is.EqualTo(3f));
        }

        [Test]
        public void Get_ReturnsDefaultForUnlistedOrNullDifficulty()
        {
            ByDifficulty<float> value = WithOverrides(1f, (m_Easy, 2f));
            Assert.That(value.Get(m_Normal), Is.EqualTo(1f));
            Assert.That(value.Get(null), Is.EqualTo(1f));
        }

        [Test]
        public void Get_ReturnsDefaultWithoutOverrides()
        {
            var value = new ByDifficulty<float>(4f);
            Assert.That(value.Get(m_Hard), Is.EqualTo(4f));
        }

        // Overrides are serialized-only, so tests set them the way the Inspector would.
        private static ByDifficulty<float> WithOverrides(float defaultValue, params (UtilityDifficulty, float)[] overrides)
        {
            var list = new ByDifficulty<float>.Override[overrides.Length];
            for (int i = 0; i < overrides.Length; i++)
                list[i] = new ByDifficulty<float>.Override { Difficulty = overrides[i].Item1, Value = overrides[i].Item2 };

            object boxed = new ByDifficulty<float>(defaultValue);
            typeof(ByDifficulty<float>).GetField("m_Overrides", BindingFlags.NonPublic | BindingFlags.Instance)
                .SetValue(boxed, list);
            return (ByDifficulty<float>)boxed;
        }
    }
}
