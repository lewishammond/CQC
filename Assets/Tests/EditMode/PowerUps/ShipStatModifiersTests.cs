using CQC.Game.Lifecycle;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.PowerUps.Tests
{
    public sealed class ShipStatModifiersTests
    {
        private GameObject m_Ship;
        private ShipStatModifiers m_Stats;

        [SetUp]
        public void SetUp()
        {
            m_Ship = new GameObject("Ship");
            m_Stats = m_Ship.AddComponent<ShipStatModifiers>();
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Ship);

        [Test]
        public void Get_WithNoEntries_ReturnsTheBaseValue()
        {
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 12f), Is.EqualTo(12f));
        }

        [Test]
        public void Get_AddsEverythingThenMultipliesEverything()
        {
            object a = new(), b = new();
            m_Stats.Add(a, ShipStat.TopSpeed, 2f, 1.5f);
            m_Stats.Add(b, ShipStat.TopSpeed, 1f, 2f);

            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo((10f + 3f) * 3f).Within(1e-4f));
            Assert.That(m_Stats.Get(ShipStat.Acceleration, 10f), Is.EqualTo(10f), "other stats are untouched");
        }

        [Test]
        public void RemoveAll_TakesBackOnlyThatSource()
        {
            object a = new(), b = new();
            m_Stats.Add(a, ShipStat.TopSpeed, 0f, 2f);
            m_Stats.Add(a, ShipStat.Acceleration, 0f, 2f);
            m_Stats.Add(b, ShipStat.TopSpeed, 5f, 1f);

            Assert.That(m_Stats.RemoveAll(a), Is.EqualTo(2));
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo(15f).Within(1e-4f));
            Assert.That(m_Stats.Get(ShipStat.Acceleration, 10f), Is.EqualTo(10f).Within(1e-4f));
        }

        [Test]
        public void Changed_FiresWhenEntriesChange_NotWhenNothingWasRemoved()
        {
            int changes = 0;
            m_Stats.Changed += () => changes++;
            object a = new();

            m_Stats.Add(a, ShipStat.TopSpeed, 1f, 1f);
            m_Stats.RemoveAll(new object());
            m_Stats.RemoveAll(a);

            Assert.That(changes, Is.EqualTo(2));
        }

        [Test]
        public void Dying_ClearsEveryEntry()
        {
            m_Stats.Add(new object(), ShipStat.ShieldCapacity, 0f, 2f);

            ((IRespawnable)m_Stats).OnDied();

            Assert.That(m_Stats.Count, Is.Zero);
            Assert.That(m_Stats.Get(ShipStat.ShieldCapacity, 10f), Is.EqualTo(10f));
        }
    }
}
