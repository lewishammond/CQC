using CQC.Game.AI.Ship.Implementations;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>Skill, the move-stick humanisers and <see cref="ReactionDelay"/>: how much error each skill adds.</summary>
    public sealed class HumaniserTests : PilotTestFixture
    {
        [Test]
        public void SkillOf_NoDifficulty_IsTheDefault()
        {
            Assert.That(UtilityDifficulty.SkillOf(null), Is.EqualTo(UtilityDifficulty.DefaultSkill));
        }

        [Test]
        public void SkillOverride_ReachesEveryStage()
        {
            var move = Make<RecordingMove>("Move");
            ShipPilot pilot = Pilot(move, null);
            pilot.SkillOverride = 0.8f;

            Step(pilot, null);

            Assert.That(move.LastContext.Skill, Is.EqualTo(0.8f).Within(0.0001f));
        }

        [Test]
        public void Humanisers_AtFullSkill_LeaveTheStickClean()
        {
            var fly = Make<FlyDirection>("Fly");
            ShipPilot pilot = Pilot(fly, Make<DirectTranslator>("Direct"), humanisers: AllHumanisers());
            pilot.SkillOverride = 1f;

            for (int i = 0; i < 100; i++)
            {
                fly.Direction = i < 50 ? Vector2.right : Vector2.up;
                Step(pilot, null);
                Assert.That(Vector2.Distance(pilot.Controls.Move, pilot.Translated.Move), Is.LessThan(0.001f), $"step {i}");
            }
        }

        [Test]
        public void Humanisers_AtZeroSkill_MakeABoundedError()
        {
            var fly = Make<FlyDirection>("Fly");
            ShipPilot pilot = Pilot(fly, Make<DirectTranslator>("Direct"), humanisers: AllHumanisers());
            pilot.SkillOverride = 0f;

            float largestError = 0f;
            for (int i = 0; i < 300; i++)
            {
                fly.Direction = (i / 50) % 2 == 0 ? Vector2.right : Vector2.up;
                Step(pilot, null);
                Assert.That(pilot.Controls.Move.magnitude, Is.LessThanOrEqualTo(1.0001f));
                largestError = Mathf.Max(largestError, Vector2.Distance(pilot.Controls.Move, pilot.Translated.Move));
            }

            Assert.That(largestError, Is.GreaterThan(0.1f));
        }

        [Test]
        public void Humanisers_NeverTouchAimOrTrigger()
        {
            var face = Make<FaceMoveIntent>("Face");
            ShipPilotProfile profile = ShipPilotProfile.Create(
                new ShipPilotProfile.ChannelBinding { fallback = Make<FlyDirection>("Fly") },
                new ShipPilotProfile.ChannelBinding { fallback = face },
                new ShipPilotProfile.ChannelBinding { fallback = Make<AlwaysFire>("Fire") },
                Translators(Make<DirectTranslator>("Direct")), null, AllHumanisers());
            Created.Add(profile);
            var pilot = new ShipPilot(profile, null, Self, new FakeKinematics(), null, 1) { SkillOverride = 0f };
            pilot.SetDecision(ShipChannel.Facing, BrainDecision.None);
            pilot.SetDecision(ShipChannel.Trigger, BrainDecision.None);

            for (int i = 0; i < 50; i++)
            {
                Step(pilot, null);
                Assert.That(pilot.Controls.Aim, Is.EqualTo(pilot.Translated.Aim));
                Assert.That(pilot.Controls.PrimaryFire, Is.EqualTo(pilot.Translated.PrimaryFire));
            }
        }

        [Test]
        public void StickLatency_AtZeroSkill_DelaysTheStick()
        {
            var fly = Make<FlyDirection>("Fly");
            ShipPilot pilot = Pilot(fly, Make<DirectTranslator>("Direct"),
                humanisers: new ShipHumaniser[] { Make<StickLatency>("Latency") });
            pilot.SkillOverride = 0f; // default max latency 0.18 s

            for (int i = 0; i < 20; i++)
                Step(pilot, null);
            fly.Direction = Vector2.up;

            Step(pilot, null); // just turned: still flying the old stick
            Assert.That(pilot.Controls.Move, Is.EqualTo(Vector2.right));

            for (int i = 0; i < 10; i++)
                Step(pilot, null); // 0.22 s later: caught up
            Assert.That(pilot.Controls.Move, Is.EqualTo(Vector2.up));
        }

        [Test]
        public void Humanisers_SameSeed_SameOutput()
        {
            Vector2[] first = RunSloppyPilot(seed: 42);
            Vector2[] second = RunSloppyPilot(seed: 42);

            Assert.That(second, Is.EqualTo(first));
        }

        private Vector2[] RunSloppyPilot(uint seed)
        {
            var fly = Make<FlyDirection>("Fly");
            ShipPilot pilot = Pilot(fly, Make<DirectTranslator>("Direct"), humanisers: AllHumanisers(), seed: seed);
            pilot.SkillOverride = 0f;
            ResetClock();

            var sticks = new Vector2[120];
            for (int i = 0; i < sticks.Length; i++)
            {
                fly.Direction = Steering.FromHeading(i * 3f);
                Step(pilot, null);
                sticks[i] = pilot.Controls.Move;
            }
            return sticks;
        }

        // ---- Perception filters ----

        [Test]
        public void ReactionDelay_AtZeroSkill_SeesTheTargetLate()
        {
            var chase = Make<ChaseTarget>("Chase");
            ShipPilot pilot = Pilot(chase, null, perception: new ShipPerceptionFilter[] { Make<ReactionDelay>("Delay") });
            pilot.SkillOverride = 0f; // default max delay 0.25 s

            Target.At = new Vector2(0f, 20f);
            for (int i = 0; i < 20; i++)
                Step(pilot, Target);

            Target.At = new Vector2(20f, 20f);
            Step(pilot, Target);

            Assert.That(pilot.GetTarget(ShipChannel.Move).Perceived.Position, Is.EqualTo(new Vector2(0f, 20f)));
        }
    }
}
