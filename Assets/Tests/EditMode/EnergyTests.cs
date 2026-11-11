using CQC.Game.Weapons;
using NUnit.Framework;

namespace CQC.Game.Ship.Tests
{
    public class EnergyTests
    {
        private static EnergyData Data() => new()
        {
            maxEnergy = 10f, costPerShot = 4f, rechargePerSecond = 5f, rechargeDelay = 1f
        };

        [Test]
        public void TrySpend_PaysForEachShotUntilEmpty()
        {
            var energy = new Energy(Data());

            Assert.That(energy.TrySpend(), Is.True);
            Assert.That(energy.TrySpend(), Is.True);
            Assert.That(energy.Current, Is.EqualTo(2f).Within(1e-4f));
            Assert.That(energy.CanAfford, Is.False);
            Assert.That(energy.TrySpend(), Is.False);
            Assert.That(energy.Current, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void Tick_RechargesOnlyAfterTheDelay()
        {
            var energy = new Energy(Data());
            energy.TrySpend();

            energy.Tick(0.9f);
            Assert.That(energy.Current, Is.EqualTo(6f).Within(1e-4f));

            energy.Tick(0.2f);
            Assert.That(energy.Current, Is.GreaterThan(6f));

            energy.Tick(10f);
            Assert.That(energy.Energy01, Is.EqualTo(1f).Within(1e-4f));
        }

        [Test]
        public void CostMultiplier_ScalesWhatEachShotCosts()
        {
            var energy = new Energy(Data()) { CostMultiplier = 0.5f };

            Assert.That(energy.TrySpend(), Is.True);
            Assert.That(energy.Current, Is.EqualTo(8f).Within(1e-4f));
            for (int i = 0; i < 4; i++)
                Assert.That(energy.TrySpend(), Is.True);
            Assert.That(energy.CanAfford, Is.False, "0 left, a shot costs 2");
        }

        [Test]
        public void RechargeMultiplier_ScalesTheRefillRate()
        {
            var energy = new Energy(Data()) { RechargeMultiplier = 2f };
            energy.TrySpend();

            energy.Tick(0.9f);
            energy.Tick(0.2f);
            Assert.That(energy.Current, Is.EqualTo(8f).Within(1e-4f), "10 per second for 0.2 s after the delay");
        }

        [Test]
        public void NoEnergyWeapon_AlwaysAffords()
        {
            var energy = new Energy(new EnergyData { maxEnergy = 0f });

            Assert.That(energy.TrySpend(), Is.True);
            Assert.That(energy.CanAfford, Is.True);
            Assert.That(energy.Energy01, Is.EqualTo(1f));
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
    

        [Test]
        public void TrySpendAmount_SharesThePoolWithShots()
        {
            var energy = new Energy(new EnergyData { maxEnergy = 100f, costPerShot = 10f, rechargePerSecond = 0f });

            Assert.That(energy.TrySpend(95f), Is.True, "a dash takes its cost from the same pool");
            Assert.That(energy.CanAfford, Is.False, "too little left for a shot");
            Assert.That(energy.TrySpend(10f), Is.False);
            Assert.That(energy.Current, Is.EqualTo(5f).Within(1e-4f), "a failed spend takes nothing");
        }
    }
}
