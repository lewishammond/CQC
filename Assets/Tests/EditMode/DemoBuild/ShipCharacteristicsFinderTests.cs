using NUnit.Framework;
using UnityEngine;

namespace CQC.Editor.DemoBuild.Tests
{
    public class ShipCharacteristicsFinderTests
    {
        private class TestProfile : ScriptableObject { }

        private class TestHolder : MonoBehaviour
        {
            public TestProfile first;
            public TestProfile second;
            public ScriptableObject sameAsFirst;
            public Material notAScriptableObject;
        }

        private GameObject prefab;
        private TestProfile profileA;
        private TestProfile profileB;

        [SetUp]
        public void SetUp()
        {
            profileA = ScriptableObject.CreateInstance<TestProfile>();
            profileB = ScriptableObject.CreateInstance<TestProfile>();
            prefab = new GameObject("TestShip");
            var holder = prefab.AddComponent<TestHolder>();
            holder.first = profileA;
            holder.second = profileB;
            holder.sameAsFirst = profileA;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(prefab);
            Object.DestroyImmediate(profileA);
            Object.DestroyImmediate(profileB);
        }

        [Test]
        public void Find_ReturnsEachReferencedProfileOnce()
        {
            var entries = ShipCharacteristicsFinder.Find(prefab);

            Assert.AreEqual(2, entries.Count);
            Assert.AreSame(profileA, entries[0].Asset);
            Assert.AreSame(profileB, entries[1].Asset);
        }

        [Test]
        public void Find_LabelsEntryWithComponentAndField()
        {
            var entries = ShipCharacteristicsFinder.Find(prefab);

            StringAssert.Contains("TestHolder", entries[0].Source);
            StringAssert.Contains("First", entries[0].Source);
        }

        [Test]
        public void Find_NullPrefab_ReturnsEmpty()
        {
            Assert.IsEmpty(ShipCharacteristicsFinder.Find(null));
        }
    }
}
