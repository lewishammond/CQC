using CQC.Game.Weapons;
using NUnit.Framework;

namespace CQC.Game.Ship.Tests
{
    public class WeaponChargeTests
    {
        private static WeaponChargeData Data() => new()
        {
            maxCharge = 10f, costPerShot = 4f, rechargePerSecond = 5f, rechargeDelay = 1f
        };

        [Test]
        public void TrySpend_PaysForEachShotUntilEmpty()
        {
            var charge = new WeaponCharge(Data());

            Assert.That(charge.TrySpend(), Is.True);
            Assert.That(charge.TrySpend(), Is.True);
            Assert.That(charge.Current, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(charge.CanAfford, Is.False);
            Assert.That(charge.TrySpend(), Is.False);
            Assert.That(charge.Current, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void Tick_RechargesOnlyAfterTheDelay()
        {
            var charge = new WeaponCharge(Data());
            charge.TrySpend();

            charge.Tick(0.9f);
            Assert.That(charge.Current, Is.EqualTo(6f).Within(1e-4f));

            charge.Tick(0.2f);
            Assert.That(charge.Current, Is.GreaterThan(6f));

            charge.Tick(10f);
            Assert.That(charge.Charge01, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void CostMultiplier_ScalesWhatEachShotCosts()
        {
            var charge = new WeaponCharge(Data()) { CostMultiplier = 0.5f };

            Assert.That(charge.TrySpend(), Is.True);
            Assert.That(charge.Current, Is.EqualTo(8f).Within(1e-4f));
            for (int i = 0; i < 4; i++)
                Assert.That(charge.TrySpend(), Is.True);
            Assert.That(charge.CanAfford, Is.False, "0 left, a shot costs 2");
        }

        [Test]
        public void RechargeMultiplier_ScalesTheRefillRate()
        {
            var charge = new WeaponCharge(Data()) { RechargeMultiplier = 2f };
            charge.TrySpend();

            charge.Tick(0.9f);
            charge.Tick(0.2f);
            Assert.That(charge.Current, Is.EqualTo(8f).Within(1e-4f), "10 per second for 0.2 s after the delay");
        }

        [Test]
        public void NoChargeWeapon_AlwaysAffords()
        {
            var charge = new WeaponCharge(new WeaponChargeData { maxCharge = 0f });

            Assert.That(charge.TrySpend(), Is.True);
            Assert.That(charge.CanAfford, Is.True);
            Assert.That(charge.Charge01, Is.EqualTo(1f));
        }

        [Test]
        public void AreaDamage_FallsOffToTheEdgeAndStopsOutside()
        {
            var area = new AreaDamageData { radius = 4f, damage = 20f };

            Assert.That(area.DamageAt(0f), Is.EqualTo(20f).Within(1e-3f));
            Assert.That(area.DamageAt(2f), Is.EqualTo(10f).Within(1e-3f));
            Assert.That(area.DamageAt(5f), Is.Zero);
            Assert.That(new AreaDamageData().IsEnabled, Is.False, "radius 0 = direct contact only");
        }
    }
}
