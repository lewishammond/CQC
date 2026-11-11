using CQC.Game.Physics;
using CQC.Game.Ship.Tuning;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    /// <summary>Speed-based wall/ram damage, critical hits, resistance and regeneration maths for ship health.</summary>
    public class ShipDamageModelTests
    {
        private ShipDamageProfile m_Profile;

        [SetUp]
        public void SetUp()
        {
            m_Profile = ScriptableObject.CreateInstance<ShipDamageProfile>();
            m_Profile.startingHealth = 100f;
            m_Profile.safeImpactSpeed = 3f;
            m_Profile.wallDamagePerSpeed = 4f;
            m_Profile.criticalWallDamage = 60f;
            m_Profile.damageResistance = 0.25f;
            m_Profile.ramDamageMultiplier = 0.5f;
            m_Profile.regenDelay = 2f;
            m_Profile.regenPerSecond = 10f;
        }

        [TearDown]
        public void TearDown() => Object.DestroyImmediate(m_Profile);

        [Test]
        public void HitsAtOrBelowSafeSpeed_DealNoDamage()
        {
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, 0f, ImpactSource.Wall), Is.Zero);
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, 3f, ImpactSource.Wall), Is.Zero);
        }

        [Test]
        public void WallDamage_GrowsLinearlyAboveSafeSpeed()
        {
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, 5f, ImpactSource.Wall), Is.EqualTo(8f).Within(1e-4f));
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, 13f, ImpactSource.Wall), Is.EqualTo(40f).Within(1e-4f));
        }

        [Test]
        public void RamDamage_UsesRamMultiplier()
        {
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, 13f, ImpactSource.Ship), Is.EqualTo(20f).Within(1e-4f));
        }

        [Test]
        public void LightLooseRocks_DealLessDamage_StaticWallsAndHeavyRocksDealFull()
        {
            m_Profile.fullDamageMassRatio = 2f;
            m_Profile.minRockDamageMultiplier = 0.2f;
            ImpactInfo Hit(float otherMass, ImpactSource source = ImpactSource.Wall) =>
                new(source, Vector2.zero, Vector2.right, new Vector2(13f, 0f), 0f, null, otherMass, 1f);

            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, Hit(0f)), Is.EqualTo(40f).Within(1e-4f));
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, Hit(5f)), Is.EqualTo(40f).Within(1e-4f));
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, Hit(1f)), Is.EqualTo(24f).Within(1e-4f));
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, Hit(1e-4f)), Is.EqualTo(8f).Within(1e-2f));
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, Hit(0.1f, ImpactSource.Ship)), Is.EqualTo(20f).Within(1e-4f));
        }

        [Test]
        public void CriticalHit_NeedsThresholdAndCanBeTurnedOff()
        {
            Assert.That(ShipDamageModel.IsCritical(m_Profile, 59f), Is.False);
            Assert.That(ShipDamageModel.IsCritical(m_Profile, 60f), Is.True);
            m_Profile.criticalWallDamage = 0f;
            Assert.That(ShipDamageModel.IsCritical(m_Profile, 1000f), Is.False);
        }

        [Test]
        public void Resistance_ReducesDamageAndRaisesEffectiveHealth()
        {
            Assert.That(ShipDamageModel.Resist(m_Profile, 40f), Is.EqualTo(30f).Within(1e-4f));
            Assert.That(ShipDamageModel.EffectiveHealth(m_Profile), Is.EqualTo(133.333f).Within(1e-2f));
        }

        [Test]
        public void SpeedForDamage_InvertsImpactDamage()
        {
            float speed = ShipDamageModel.SpeedForDamage(m_Profile, 60f);
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, speed, ImpactSource.Wall), Is.EqualTo(60f).Within(1e-3f));
            float ramSpeed = ShipDamageModel.SpeedForDamage(m_Profile, 60f, ImpactSource.Ship);
            Assert.That(ShipDamageModel.ImpactDamage(m_Profile, ramSpeed, ImpactSource.Ship), Is.EqualTo(60f).Within(1e-3f));
        }

        [Test]
        public void TimeToFullRegen_CountsDelayAndIsInfiniteWithoutRegen()
        {
            Assert.That(ShipDamageModel.TimeToFullRegen(m_Profile, 50f), Is.EqualTo(7f).Within(1e-4f));
            Assert.That(ShipDamageModel.TimeToFullRegen(m_Profile, 100f), Is.Zero);
            m_Profile.regenPerSecond = 0f;
            Assert.That(float.IsPositiveInfinity(ShipDamageModel.TimeToFullRegen(m_Profile, 50f)), Is.True);
        }

        [Test]
        public void DamageMacros_ReadBackWhatTheyWrite()
        {
            foreach (ShipDamageMacros.Macro macro in ShipDamageMacros.All)
            {
                foreach (float t in new[] { 0f, 0.25f, 0.5f, 0.9f })
                {
                    macro.Write(m_Profile, t);
                    Assert.That(macro.Read(m_Profile), Is.EqualTo(t).Within(0.02f), macro.Name);
                }
            }
        }
    }
}
