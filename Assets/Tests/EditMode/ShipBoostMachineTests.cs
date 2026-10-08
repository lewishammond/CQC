using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.Ship.Tests
{
    public class ShipBoostMachineTests
    {
        private const float k_Dt = 0.02f;

        private static ShipBoostTuning Tuning => new()
        {
            EnergyMax = 100f,
            RegenPerSecond = 50f,
            RegenDelay = 0.5f,
            DrainPerSecond = 40f,
            HoldDelay = 0.15f,
            BoostMultiplier = 1.5f,
            DashCost = 30f,
            DashDuration = 0.1f,
            DashCooldown = 0.3f
        };

        private static ShipBoostMachine Hold(ShipBoostMachine machine, bool held, float seconds)
        {
            ShipBoostTuning tuning = Tuning;
            for (float t = 0f; t < seconds - 0.0001f; t += k_Dt)
                machine.Step(held, Vector2.right, tuning, k_Dt);
            return machine;
        }

        [Test]
        public void Press_DashesImmediatelyAndSpendsEnergy()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            ShipBoostEvents events = machine.Step(true, Vector2.right, Tuning, k_Dt);

            Assert.That(events.DashStarted, Is.True);
            Assert.That(machine.IsDashing, Is.True);
            Assert.That(machine.DashDirection, Is.EqualTo(Vector2.right));
            Assert.That(machine.Energy, Is.EqualTo(70f));
        }

        [Test]
        public void Tap_EndsDashWithoutBoosting()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine = Hold(machine, true, k_Dt);
            machine = Hold(machine, false, 0.2f);

            Assert.That(machine.Phase, Is.EqualTo(ShipBoostPhase.Idle));
        }

        [Test]
        public void HoldPastDelay_RollsIntoBoostThatDrains()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine = Hold(machine, true, 0.5f);

            Assert.That(machine.IsBoosting, Is.True);
            Assert.That(machine.SpeedMultiplier(Tuning), Is.EqualTo(1.5f));
            Assert.That(machine.Energy, Is.LessThan(70f));
        }

        [Test]
        public void Cooldown_BlocksAnImmediateSecondDash()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine = Hold(machine, true, k_Dt);
            machine = Hold(machine, false, 0.12f);
            ShipBoostEvents events = machine.Step(true, Vector2.right, Tuning, k_Dt);

            Assert.That(events.DashStarted, Is.False);
            Assert.That(machine.Energy, Is.EqualTo(70f).Within(0.001f));
        }

        [Test]
        public void Energy_RefillsOnlyAfterRegenDelay()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine = Hold(machine, true, k_Dt);
            machine = Hold(machine, false, 0.4f);
            Assert.That(machine.Energy, Is.EqualTo(70f).Within(0.001f));

            machine = Hold(machine, false, 0.6f);
            Assert.That(machine.Energy, Is.GreaterThan(70f));
        }

        [Test]
        public void EmptyEnergy_EndsBoostUntilReleased()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine = Hold(machine, true, 3f);

            // Energy refills while the button is still held, but boost must not flicker back on.
            Assert.That(machine.IsBoosting, Is.False);
            Assert.That(machine.Energy, Is.GreaterThan(0f));

            machine = Hold(machine, false, k_Dt);
            machine.Energy = Tuning.EnergyMax;
            machine = Hold(machine, true, 0.3f);
            Assert.That(machine.IsBoosting, Is.True, "a fresh press after release should boost again");
        }

        [Test]
        public void NotEnoughEnergyForDash_HeldButtonStillBoosts()
        {
            ShipBoostMachine machine = ShipBoostMachine.Create(Tuning);
            machine.Energy = 10f;
            ShipBoostEvents events = machine.Step(true, Vector2.right, Tuning, k_Dt);
            Assert.That(events.DashStarted, Is.False);

            machine = Hold(machine, true, 0.2f);
            Assert.That(machine.IsBoosting, Is.True);
        }
    }
}
