using CQC.Game.AI.Ship.Implementations;
using CQC.Game.AI.Utility.Runtime;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>Shot maths (<see cref="ShotAssessment"/>) and the <see cref="FireAtTarget"/> trigger behaviour.</summary>
    public sealed class ShootTests : PilotTestFixture
    {
        private const float k_Radius = 0.75f;
        private const float k_Dodge = 10f;

        private static ShipSnapshot Snapshot(Vector2 position, Vector2 velocity = default, float heading = 0f) => new()
        {
            Position = position, Velocity = velocity, HeadingDegrees = heading, IsValid = true
        };

        // ---- Hit chance ----

        [Test]
        public void HitChance_StillTargetDeadAhead_IsHigh()
        {
            var guns = new FakeArmament { Barrel = Vector2.up };
            float chance = ShotAssessment.HitChance(Snapshot(Vector2.zero), Snapshot(new Vector2(0f, 20f)), guns, k_Radius,
                k_Dodge, false, default, default);

            Assert.That(chance, Is.GreaterThan(0.8f));
        }

        [Test]
        public void HitChance_FarTargetCrossingTheBarrel_IsLow()
        {
            var guns = new FakeArmament { Barrel = Vector2.up };
            float chance = ShotAssessment.HitChance(Snapshot(Vector2.zero), Snapshot(new Vector2(0f, 80f), new Vector2(15f, 0f)),
                guns, k_Radius, k_Dodge, false, default, default);

            Assert.That(chance, Is.LessThan(0.1f));
        }

        [Test]
        public void HitChance_TargetBeyondRange_IsZero()
        {
            var guns = new FakeArmament { Barrel = Vector2.up };
            float chance = ShotAssessment.HitChance(Snapshot(Vector2.zero), Snapshot(new Vector2(0f, 500f)), guns, k_Radius,
                k_Dodge, false, default, default);

            Assert.That(chance, Is.Zero);
        }

        [Test]
        public void HitChance_BarrelPointingAway_IsZero()
        {
            var guns = new FakeArmament { Barrel = Vector2.down };
            float chance = ShotAssessment.HitChance(Snapshot(Vector2.zero), Snapshot(new Vector2(0f, 20f)), guns, k_Radius,
                k_Dodge, false, default, default);

            Assert.That(chance, Is.Zero);
        }

        // ---- Self-hit risk ----

        [Test]
        public void SelfHitRisk_FastShotWhileFlyingForward_IsZero()
        {
            var guns = new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f) };
            float risk = ShotAssessment.SelfHitRisk(Snapshot(Vector2.zero, new Vector2(0f, 5f)), new Vector2(0f, 10f),
                new FakeKinematics(), guns, k_Radius, false, default);

            Assert.That(risk, Is.Zero);
        }

        [Test]
        public void SelfHitRisk_AcceleratingIntoASlowShot_IsHigh()
        {
            var guns = new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f), Speed = 4f };
            float risk = ShotAssessment.SelfHitRisk(Snapshot(Vector2.zero), new Vector2(0f, 10f), new FakeKinematics(), guns,
                k_Radius, false, default);

            Assert.That(risk, Is.GreaterThan(0.9f));
        }

        [Test]
        public void SelfHitRisk_HoldingStillBehindASlowShot_IsZero()
        {
            var guns = new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f), Speed = 4f };
            float risk = ShotAssessment.SelfHitRisk(Snapshot(Vector2.zero), Vector2.zero, new FakeKinematics(), guns, k_Radius,
                false, default);

            Assert.That(risk, Is.Zero);
        }

        // ---- Helpers ----

        [Test]
        public void ClosestApproach_HeadOn_MeetsAtZero()
        {
            float miss = ShotAssessment.ClosestApproach(new Vector2(0f, 10f), new Vector2(0f, -5f), 5f, out float seconds);

            Assert.That(miss, Is.EqualTo(0f).Within(1e-4f));
            Assert.That(seconds, Is.EqualTo(2f).Within(1e-4f));
        }

        [Test]
        public void PlannedVelocity_NoMoveWithFlightAssist_IsStop()
        {
            MoveIntent none = default;
            Vector2 planned = ShotAssessment.PlannedVelocity(Snapshot(Vector2.zero, new Vector2(3f, 0f)), in none, new FakeKinematics());

            Assert.That(planned, Is.EqualTo(Vector2.zero));
        }

        // ---- Fire At Target ----

        private ShipPilot ShootingPilot(FakeArmament guns, Vector2 flyDirection)
        {
            var fly = Make<FlyDirection>("Fly");
            fly.Direction = flyDirection;
            var face = Make<FaceDirection>("Face");
            return FullPilot(fly, face, Make<FireAtTarget>("Fire"), Translators(null), armament: guns);
        }

        private void StepShooting(ShipPilot pilot, Object target)
        {
            BrainDecision decision = target != null
                ? new BrainDecision(0, 0, null, target, "test", 1f, -1, 0f, 0f, 0, false)
                : BrainDecision.None;
            pilot.SetDecision(ShipChannel.Trigger, decision);
            Step(pilot, target);
        }

        [Test]
        public void FireAtTarget_SafeShotAtATarget_WantsFire()
        {
            Target.At = new Vector2(0f, 20f);
            ShipPilot pilot = ShootingPilot(new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f) }, Vector2.up);

            StepShooting(pilot, Target);

            Assert.That(pilot.Intent.Trigger.WantsFire, Is.True);
            Assert.That(pilot.Intent.Trigger.MaxAimError, Is.GreaterThan(0f));
        }

        [Test]
        public void FireAtTarget_NoTarget_Holds()
        {
            ShipPilot pilot = ShootingPilot(new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f) }, Vector2.up);

            StepShooting(pilot, null);

            Assert.That(pilot.Intent.Trigger.WantsFire, Is.False);
        }

        [Test]
        public void FireAtTarget_WouldFlyIntoItsOwnShot_Holds()
        {
            Target.At = new Vector2(0f, 6f);
            var slowShot = new FakeArmament { Barrel = Vector2.up, Muzzle = new Vector2(0f, 1f), Speed = 4f };
            ShipPilot pilot = ShootingPilot(slowShot, Vector2.up);

            StepShooting(pilot, Target);

            Assert.That(pilot.Intent.Trigger.WantsFire, Is.False);
        }
    }
}
