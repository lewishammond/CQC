using CQC.Game.AI.Ship.PowerUps;
using CQC.Game.PowerUps;
using NUnit.Framework;

namespace CQC.Game.PowerUps.Tests
{
    public sealed class PowerUpAdvisorTests
    {
        [Test]
        public void Heal_IsWorthlessAtFullHealth_AndWantedWhenHurt()
        {
            Assert.That(PowerUpAdvisor.Need(PowerUpRole.Heal, 1f, 1f, 1f, false, true), Is.Zero);
            Assert.That(PowerUpAdvisor.Need(PowerUpRole.Heal, 0.2f, 1f, 1f, false, true), Is.EqualTo(1f));
        }

        [Test]
        public void Offence_IsWantedMoreInAFightThanCruising()
        {
            Assert.That(PowerUpAdvisor.Need(PowerUpRole.Offence, 1f, 1f, 0.2f, true, false),
                Is.GreaterThan(PowerUpAdvisor.Need(PowerUpRole.Offence, 1f, 1f, 0.2f, false, true)));
        }

        [Test]
        public void Desire_IsZeroBeyondDetourRange()
        {
            float range = PowerUpAdvisor.DetourRange(0.5f);
            Assert.That(PowerUpAdvisor.Desire(1f, range + 0.1f, 0.5f), Is.Zero);
        }

        [Test]
        public void Desire_LowSkillWantsLessAndLooksCloser()
        {
            Assert.That(PowerUpAdvisor.DetourRange(0f), Is.LessThan(PowerUpAdvisor.DetourRange(1f)));
            Assert.That(PowerUpAdvisor.Desire(1f, 5f, 0f), Is.LessThan(PowerUpAdvisor.Desire(1f, 5f, 1f)));
        }
    }
}
