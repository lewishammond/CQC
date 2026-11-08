using NUnit.Framework;

namespace CQC.Game.ShipDefinition.Tests
{
    public sealed class ShipStatRatingTests
    {
        [Test]
        public void Normalise_MapsLowestToMinAndHighestToMax()
        {
            var ratings = new int[3];
            ShipStatMath.Normalise(new[] { 10f, 20f, 30f }, ratings);
            Assert.AreEqual(new[] { ShipStatMath.MinRating, 6, ShipDisplayStats.MaxValue }, ratings);
        }

        [Test]
        public void Normalise_AllEqual_GivesMidRating()
        {
            var ratings = new int[2];
            ShipStatMath.Normalise(new[] { 5f, 5f }, ratings);
            Assert.AreEqual(new[] { ShipStatMath.MidRating, ShipStatMath.MidRating }, ratings);
        }

        [Test]
        public void SustainedShotsPerSecond_CyclesBurstDelayAndRefill()
        {
            // 25 shots in 2.5 s, 0.5 s delay, 5 s refill -> 25 / 8.
            Assert.AreEqual(3.125f, ShipStatMath.SustainedShotsPerSecond(10f, 100f, 4f, 20f, 0.5f), 1e-4f);
            Assert.AreEqual(10f, ShipStatMath.SustainedShotsPerSecond(10f, 0f, 4f, 20f, 0.5f), 1e-4f);
        }

        [Test]
        public void Dps_EnergyStarvedWeapon_IsLowerThanUnlimited()
        {
            var starved = ShipStatMath.Dps(3f, 10f, 40f, 4f, 10f, 0.5f);
            var unlimited = ShipStatMath.Dps(3f, 10f, 0f, 0f, 0f, 0f);
            Assert.AreEqual(30f, unlimited, 1e-4f);
            Assert.Less(starved, unlimited);
        }

        [Test]
        public void EffectiveHp_AccountsForResistance()
        {
            Assert.AreEqual(200f, ShipStatMath.EffectiveHp(100f, 0.5f), 1e-3f);
        }

        [Test]
        public void Energy_BiggerPoolWithMatchingRecharge_ScoresHigher()
        {
            Assert.Greater(ShipStatMath.Energy(11f, 110f, 4f, 44f, 0.5f), ShipStatMath.Energy(10f, 100f, 4f, 40f, 0.5f));
        }

        [Test]
        public void Energy_FasterRecharge_ScoresHigher()
        {
            Assert.Greater(ShipStatMath.Energy(10f, 100f, 4f, 30f, 0.5f), ShipStatMath.Energy(10f, 100f, 4f, 10f, 0.5f));
        }
    }
}
