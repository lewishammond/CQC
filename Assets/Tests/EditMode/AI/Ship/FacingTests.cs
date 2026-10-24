using CQC.Game.AI.Ship.Implementations;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>
    /// The Facing channel end to end: the firing solution, the Facing behaviours, <see cref="AimTranslator"/> and the
    /// aim humanisers.
    /// </summary>
    public sealed class FacingTests : PilotTestFixture
    {
        // ---- Firing solution ----

        [Test]
        public void FiringSolution_StillTarget_AimsStraightAtIt()
        {
            var target = new ShipSnapshot { Position = new Vector2(0f, 40f), IsValid = true };

            bool solved = TargetPrediction.FiringSolution(Vector2.zero, Vector2.zero, in target, 50f, 2f,
                out Vector2 direction, out float seconds);

            Assert.That(solved, Is.True);
            Assert.That(Vector2.Angle(direction, Vector2.up), Is.LessThan(0.01f));
            Assert.That(seconds, Is.EqualTo(0.8f).Within(0.001f));
        }

        [Test]
        public void FiringSolution_CrossingTargetAndMovingShooter_ShotMeetsTheTarget()
        {
            var target = new ShipSnapshot
            {
                Position = new Vector2(5f, 40f), Velocity = new Vector2(12f, -4f), IsValid = true
            };
            Vector2 muzzle = new(0.5f, 1f);
            Vector2 shooterVelocity = new(-6f, 3f);
            const float speed = 50f;

            bool solved = TargetPrediction.FiringSolution(muzzle, shooterVelocity, in target, speed, 3f,
                out Vector2 direction, out float seconds);

            // Fly the shot the way Bullet.StartFire launches it: muzzle speed along the barrel plus our velocity.
            Vector2 shot = muzzle + (direction * speed + shooterVelocity) * seconds;
            Vector2 hit = target.Position + target.Velocity * seconds;
            Assert.That(solved, Is.True);
            Assert.That(Vector2.Distance(shot, hit), Is.LessThan(0.05f));
        }

        [Test]
        public void FiringSolution_BeyondShotLifetime_HasNoSolution()
        {
            var target = new ShipSnapshot { Position = new Vector2(0f, 200f), IsValid = true };

            bool solved = TargetPrediction.FiringSolution(Vector2.zero, Vector2.zero, in target, 50f, 1f,
                out _, out _);

            Assert.That(solved, Is.False);
        }

        [Test]
        public void FiringSolution_TargetOutrunningTheShot_HasNoSolution()
        {
            var target = new ShipSnapshot
            {
                Position = new Vector2(0f, 20f), Velocity = new Vector2(0f, 60f), IsValid = true
            };

            bool solved = TargetPrediction.FiringSolution(Vector2.zero, Vector2.zero, in target, 50f, 10f,
                out _, out _);

            Assert.That(solved, Is.False);
        }

        // ---- Face Target (Lead) ----

        [Test]
        public void FaceTargetLead_AtFullSkill_PointsTheBarrelAlongTheFiringSolution()
        {
            // The barrel points 10° left of the nose, so the nose must sit 10° right of the solution.
            var armament = new FakeArmament { Barrel = Steering.Rotate(Vector2.up, 10f) };
            Target.At = new Vector2(10f, 40f);
            Target.Moving = new Vector2(-15f, 0f);
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), Make<FaceTargetLead>("Lead"), null,
                Translators(), armament: armament);
            pilot.SkillOverride = 1f;

            StepFacing(pilot, Target);

            var target = new ShipSnapshot { Position = Target.At, Velocity = Target.Moving, IsValid = true };
            TargetPrediction.FiringSolution(armament.Muzzle, Vector2.zero, in target, armament.Speed,
                armament.Lifetime, out Vector2 solution, out _);
            Vector2 barrelThen = Steering.Rotate(pilot.Intent.Facing.Direction, 10f);
            Assert.That(Vector2.Angle(barrelThen, solution), Is.LessThan(0.1f));
        }

        [Test]
        public void FaceTargetLead_AtZeroSkill_MisjudgesTheLead()
        {
            var armament = new FakeArmament();
            Target.At = new Vector2(0f, 40f);
            Target.Moving = new Vector2(20f, 0f);
            var target = new ShipSnapshot { Position = Target.At, Velocity = Target.Moving, IsValid = true };
            TargetPrediction.FiringSolution(armament.Muzzle, Vector2.zero, in target, armament.Speed,
                armament.Lifetime, out Vector2 solution, out _);

            float largestError = 0f;
            for (uint seed = 1; seed <= 8; seed++)
            {
                ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), Make<FaceTargetLead>("Lead"), null,
                    Translators(), armament: armament, seed: seed);
                pilot.SkillOverride = 0f;
                StepFacing(pilot, Target);
                largestError = Mathf.Max(largestError, Vector2.Angle(pilot.Intent.Facing.Direction, solution));
            }

            Assert.That(largestError, Is.GreaterThan(1f));
        }

        [Test]
        public void FaceTargetLead_Unarmed_LooksStraightAtTheTarget()
        {
            Target.At = new Vector2(30f, 0f);
            Target.Moving = new Vector2(0f, 20f);
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), Make<FaceTargetLead>("Lead"), null, Translators());

            StepFacing(pilot, Target);

            Assert.That(pilot.Intent.Facing.Mode, Is.EqualTo(FacingMode.LookAt));
            Assert.That(pilot.Intent.Facing.Point, Is.EqualTo(Target.At));
        }

        // ---- Face Travel Direction ----

        [Test]
        public void FaceTravelDirection_FacesTheMovePoint()
        {
            Target.At = new Vector2(30f, 0f);
            ShipPilot pilot = FullPilot(Make<RecordingMove>("Move"), Make<FaceTravelDirection>("Travel"), null,
                Translators());

            Step(pilot, Target);

            Assert.That(Vector2.Angle(pilot.Intent.Facing.Direction, Vector2.right), Is.LessThan(0.01f));
        }

        [Test]
        public void FaceTravelDirection_FacesTheWantedVelocity()
        {
            var fly = Make<FlyDirection>("Fly");
            fly.Direction = Vector2.down;
            ShipPilot pilot = FullPilot(fly, Make<FaceTravelDirection>("Travel"), null, Translators());

            Step(pilot, null);

            Assert.That(Vector2.Angle(pilot.Intent.Facing.Direction, Vector2.down), Is.LessThan(0.01f));
        }

        // ---- Aim translator ----

        [Test]
        public void AimTranslator_AimsAlongTheFacingIntent()
        {
            var face = Make<FaceDirection>("Face");
            face.Direction = Vector2.right;
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")));

            Step(pilot, null);

            Assert.That(Vector2.Angle(pilot.Translated.Aim, Vector2.right), Is.LessThan(0.01f));
        }

        [Test]
        public void AimTranslator_WithinTolerance_HoldsTheNoseStill()
        {
            Self.Heading = -90f; // nose along +X
            var face = Make<FaceDirection>("Face");
            face.Direction = Steering.Rotate(Vector2.right, 2f);
            face.Tolerance = 3f;
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")));

            Step(pilot, null);

            Assert.That(Vector2.Angle(pilot.Translated.Aim, Vector2.right), Is.LessThan(0.01f));
        }

        [Test]
        public void AimTranslator_SweepingDirection_AimsAheadOfIt()
        {
            var face = Make<FaceDirection>("Face");
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")));

            const float degreesPerSecond = 60f;
            float heading = 0f;
            for (int i = 0; i < 50; i++)
            {
                face.Direction = Steering.FromHeading(heading);
                Self.Heading = heading;
                Step(pilot, null);
                heading += degreesPerSecond * k_Dt;
            }

            float wantedHeading = heading - degreesPerSecond * k_Dt;
            float lead = Vector2.SignedAngle(Steering.FromHeading(wantedHeading), pilot.Translated.Aim);
            Assert.That(lead, Is.GreaterThan(3f), "should aim ahead in the direction of the sweep");
            Assert.That(lead, Is.LessThanOrEqualTo(15.01f), "lead is capped");
        }

        [Test]
        public void AimTranslator_HoldsFireUntilTheNoseIsOnAim()
        {
            var face = Make<FaceDirection>("Face");
            face.Direction = Vector2.right;
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, Make<AlwaysFire>("Fire"),
                Translators(Make<AimTranslator>("Aim")));
            pilot.SkillOverride = 1f;

            Self.Heading = 0f; // nose up, 90° off
            Step(pilot, null);
            bool firedOffAim = pilot.Translated.PrimaryFire;

            Self.Heading = -90f; // nose along +X
            Step(pilot, null);

            Assert.That(firedOffAim, Is.False);
            Assert.That(pilot.Translated.PrimaryFire, Is.True);
        }

        // ---- Aim humanisers ----

        private ShipHumaniser[] AimHumanisers() => new ShipHumaniser[]
        {
            Make<AimLatency>("Aim Latency"), Make<AimOvershoot>("Aim Overshoot"), Make<AimWander>("Aim Wander")
        };

        [Test]
        public void AimHumanisers_AtFullSkill_LeaveTheAimAlone()
        {
            var face = Make<FaceDirection>("Face");
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")),
                AimHumanisers());
            pilot.SkillOverride = 1f;

            for (int i = 0; i < 100; i++)
            {
                face.Direction = i < 50 ? Vector2.up : Vector2.right;
                Step(pilot, null);
                Assert.That(Vector2.Angle(pilot.Controls.Aim, pilot.Translated.Aim), Is.LessThan(0.01f));
            }
        }

        [Test]
        public void AimLatency_AtZeroSkill_DelaysTheAim()
        {
            var face = Make<FaceDirection>("Face");
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")),
                new ShipHumaniser[] { Make<AimLatency>("Aim Latency") });
            pilot.SkillOverride = 0f; // default max latency 0.25 s

            for (int i = 0; i < 20; i++)
                Step(pilot, null);
            face.Direction = Vector2.right;
            Step(pilot, null);

            Assert.That(Vector2.Angle(pilot.Controls.Aim, Vector2.up), Is.LessThan(0.01f), "still the old aim");
        }

        [Test]
        public void AimOvershoot_AtZeroSkill_SwingsPastABigTurn()
        {
            var face = Make<FaceDirection>("Face");
            face.Direction = Vector2.right; // 90° right of the nose
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")),
                new ShipHumaniser[] { Make<AimOvershoot>("Aim Overshoot") });
            pilot.SkillOverride = 0f;

            float furthest = 0f;
            for (int i = 0; i < 100; i++)
            {
                Step(pilot, null);
                furthest = Mathf.Min(furthest, Vector2.SignedAngle(Vector2.up, pilot.Controls.Aim));
            }

            Assert.That(furthest, Is.LessThan(-92f), "should swing past -90°");
            Assert.That(Vector2.Angle(pilot.Controls.Aim, Vector2.right), Is.LessThan(1f), "and settle on it");
        }

        [Test]
        public void AimWander_AtZeroSkill_WobblesTheSameWayForTheSameSeed()
        {
            float[] first = WanderRun(seed: 3);
            float[] second = WanderRun(seed: 3);

            float largest = 0f;
            for (int i = 0; i < first.Length; i++)
            {
                Assert.That(second[i], Is.EqualTo(first[i]));
                largest = Mathf.Max(largest, Mathf.Abs(first[i]));
            }

            Assert.That(largest, Is.GreaterThan(1f));
            Assert.That(largest, Is.LessThanOrEqualTo(8.01f));
        }

        private float[] WanderRun(uint seed)
        {
            ResetClock();
            var face = Make<FaceDirection>("Face");
            face.Direction = Vector2.right; // a swing, so the full drift applies
            ShipPilot pilot = FullPilot(Make<FlyDirection>("Fly"), face, null, Translators(Make<AimTranslator>("Aim")),
                new ShipHumaniser[] { Make<AimWander>("Aim Wander") }, seed: seed);
            pilot.SkillOverride = 0f;

            var drift = new float[200];
            for (int i = 0; i < drift.Length; i++)
            {
                Step(pilot, null);
                drift[i] = Vector2.SignedAngle(pilot.Translated.Aim, pilot.Controls.Aim);
            }
            return drift;
        }
    }
}
