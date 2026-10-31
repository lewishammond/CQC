using CQC.Game.Lifecycle;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.PowerUps.Tests
{
    public sealed class ShipPowerUpsTests
    {
        private GameObject m_Ship;
        private ShipStatModifiers m_Stats;
        private ShipPowerUps m_PowerUps;
        private StatBuffEffect m_Speed;
        private int m_Started, m_Refreshed, m_Ended;

        [SetUp]
        public void SetUp()
        {
            m_Ship = new GameObject("Ship");
            m_Stats = m_Ship.AddComponent<ShipStatModifiers>();
            m_PowerUps = m_Ship.AddComponent<ShipPowerUps>();
            m_Speed = Effect(10f, RepickupPolicy.Refresh);
            m_Started = m_Refreshed = m_Ended = 0;
            m_PowerUps.EffectStarted += _ => m_Started++;
            m_PowerUps.EffectRefreshed += _ => m_Refreshed++;
            m_PowerUps.EffectEnded += _ => m_Ended++;
        }

        [TearDown]
        public void TearDown()
        {
            Object.DestroyImmediate(m_Ship);
            Object.DestroyImmediate(m_Speed);
        }

        private static StatBuffEffect Effect(float seconds, RepickupPolicy policy)
        {
            var effect = ScriptableObject.CreateInstance<StatBuffEffect>();
            effect.SetForTests(seconds, policy);
            effect.SetModifiersForTests(new StatBuffEffect.Modifier(ShipStat.TopSpeed, 0f, 2f));
            return effect;
        }

        [Test]
        public void TryApply_StartsTheEffectAndAppliesItsStats()
        {
            Assert.That(m_PowerUps.TryApply(m_Speed), Is.True);

            Assert.That(m_PowerUps.Count, Is.EqualTo(1));
            Assert.That(m_PowerUps.IsActive(m_Speed), Is.True);
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo(20f).Within(1e-4f));
            Assert.That(m_Started, Is.EqualTo(1));
        }

        [Test]
        public void Refresh_RestartsTheTimerWithoutStacking()
        {
            m_PowerUps.TryApply(m_Speed);
            m_PowerUps.Tick(6f);

            Assert.That(m_PowerUps.TryApply(m_Speed), Is.True);

            Assert.That(m_PowerUps.Count, Is.EqualTo(1));
            Assert.That(m_PowerUps[0].Remaining, Is.EqualTo(10f).Within(1e-4f));
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo(20f).Within(1e-4f), "not x4");
            Assert.That(m_Started, Is.EqualTo(1));
            Assert.That(m_Refreshed, Is.EqualTo(1));
        }

        [Test]
        public void Extend_AddsAnotherFullDurationToTheTimeLeft()
        {
            var effect = Effect(10f, RepickupPolicy.Extend);
            m_PowerUps.TryApply(effect);
            m_PowerUps.Tick(6f);

            m_PowerUps.TryApply(effect);

            Assert.That(m_PowerUps[0].Remaining, Is.EqualTo(14f).Within(1e-4f));
            Assert.That(m_PowerUps[0].Remaining01, Is.EqualTo(1f).Within(1e-4f), "the HUD bar starts full again");
            Object.DestroyImmediate(effect);
        }

        [Test]
        public void Effect_EndsWhenItRunsOut_AndUndoesItsStats()
        {
            m_PowerUps.TryApply(m_Speed);

            m_PowerUps.Tick(9.9f);
            Assert.That(m_PowerUps.IsActive(m_Speed), Is.True);
            m_PowerUps.Tick(0.2f);

            Assert.That(m_PowerUps.Count, Is.Zero);
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo(10f).Within(1e-4f));
            Assert.That(m_Ended, Is.EqualTo(1));
        }

        [Test]
        public void EffectsEndInTheirOwnTime_AndTheRestKeepTheirOrder()
        {
            var shortOne = Effect(2f, RepickupPolicy.Refresh);
            var longOne = Effect(20f, RepickupPolicy.Refresh);
            m_PowerUps.TryApply(shortOne);
            m_PowerUps.TryApply(m_Speed);
            m_PowerUps.TryApply(longOne);

            m_PowerUps.Tick(3f);

            Assert.That(m_PowerUps.Count, Is.EqualTo(2));
            Assert.That(m_PowerUps[0].Effect, Is.SameAs(m_Speed));
            Assert.That(m_PowerUps[1].Effect, Is.SameAs(longOne));
            Object.DestroyImmediate(shortOne);
            Object.DestroyImmediate(longOne);
        }

        [Test]
        public void Dying_EndsEverything_AndNothingCanBeCollectedUntilRespawn()
        {
            m_PowerUps.TryApply(m_Speed);

            ((IRespawnable)m_PowerUps).OnDied();

            Assert.That(m_PowerUps.Count, Is.Zero);
            Assert.That(m_Ended, Is.EqualTo(1));
            Assert.That(m_Stats.Get(ShipStat.TopSpeed, 10f), Is.EqualTo(10f).Within(1e-4f));
            Assert.That(m_PowerUps.TryApply(m_Speed), Is.False);

            ((IRespawnable)m_PowerUps).OnRespawned();
            Assert.That(m_PowerUps.TryApply(m_Speed), Is.True);
        }
    }
}
