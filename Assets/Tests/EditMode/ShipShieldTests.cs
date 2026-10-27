using CQC.Game.Physics;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>Shield absorption, overflow, breaking, dented refill and the background reboot after a break.</summary>
    public class ShipShieldTests
    {
        private ShipDamageProfile m_Profile;
        private ShipShield m_Shield;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<ShipDamageProfile>();
            m_Profile.shieldCapacity = 20f;
            m_Profile.shieldRechargeDelay = 2f;
            m_Profile.shieldRechargePerSecond = 5f;
            m_Profile.shieldRebootTime = 4f;
            m_Shield = new ShipShield(m_Profile);
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Profile);

        [Test]
        public void StartsFullAndOnline()
        {
            Assert.That(m_Shield.Charge, Is.EqualTo(20f));
            Assert.That(m_Shield.IsOnline, Is.True);
            Assert.That(m_Shield.IsRebooting, Is.False);
        }

        [Test]
        public void HitSmallerThanCharge_IsFullyAbsorbed()
        {
            float absorbed = m_Shield.Absorb(8f, 0f, out bool broke);
            Assert.That(absorbed, Is.EqualTo(8f));
            Assert.That(broke, Is.False);
            Assert.That(m_Shield.Charge, Is.EqualTo(12f));
        }

        [Test]
        public void HitBiggerThanCharge_AbsorbsWhatIsLeftAndBreaks()
        {
            m_Shield.Absorb(15f, 0f, out _);
            float absorbed = m_Shield.Absorb(10f, 0.1f, out bool broke);
            Assert.That(absorbed, Is.EqualTo(5f), "the other 5 spills onto the hull");
            Assert.That(broke, Is.True);
            Assert.That(m_Shield.IsOnline, Is.False);
            Assert.That(m_Shield.IsRebooting, Is.True);
        }

        [Test]
        public void BrokenShield_AbsorbsNothing()
        {
            m_Shield.Absorb(20f, 0f, out _);
            Assert.That(m_Shield.Absorb(5f, 0.1f, out bool broke), Is.Zero);
            Assert.That(broke, Is.False);
        }

        [Test]
        public void DentedShield_RefillsOnlyAfterDelay()
        {
            m_Shield.Absorb(10f, 0f, out _);
            m_Shield.Tick(1f, 1f);
            Assert.That(m_Shield.Charge, Is.EqualTo(10f), "still inside the recharge delay");
            m_Shield.Tick(1f, 3f);
            Assert.That(m_Shield.Charge, Is.EqualTo(15f).Within(1e-4f));
        }

        [Test]
        public void BrokenShield_RebootsOverRebootTimeThenComesOnlineFull()
        {
            m_Shield.Absorb(20f, 0f, out _);
            bool restored = false;
            for (int i = 1; i <= 39; i++)
                restored |= m_Shield.Tick(0.1f, i * 0.1f);
            Assert.That(restored, Is.False, "not yet: 3.9 of 4 seconds");
            Assert.That(m_Shield.IsOnline, Is.False);

            Assert.That(m_Shield.Tick(0.11f, 4.01f), Is.True);
            Assert.That(m_Shield.IsOnline, Is.True);
            Assert.That(m_Shield.Charge, Is.EqualTo(20f));
        }

        [Test]
        public void Reset_RestoresFullOnlineShield()
        {
            m_Shield.Absorb(20f, 0f, out _);
            m_Shield.Reset();
            Assert.That(m_Shield.IsOnline, Is.True);
            Assert.That(m_Shield.Charge, Is.EqualTo(20f));
        }

        [Test]
        public void NoCapacity_MeansNoShield()
        {
            m_Profile.shieldCapacity = 0f;
            var shield = new ShipShield(m_Profile);
            Assert.That(shield.IsOnline, Is.False);
            Assert.That(shield.IsRebooting, Is.False);
            Assert.That(shield.Absorb(5f, 0f, out _), Is.Zero);
            Assert.That(shield.Tick(1f, 1f), Is.False);
        }

        [Test]
        public void OnlyWeaponsHitShields()
        {
            Assert.That(ShipDamageModel.HitsShield(ImpactSource.Bullet), Is.True);
            Assert.That(ShipDamageModel.HitsShield(ImpactSource.Explosion), Is.True);
            Assert.That(ShipDamageModel.HitsShield(ImpactSource.Wall), Is.False);
            Assert.That(ShipDamageModel.HitsShield(ImpactSource.Ship), Is.False);
        }
    }
}
