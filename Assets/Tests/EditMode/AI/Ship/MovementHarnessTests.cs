using System.Collections.Generic;
using CQC.Game.AI.Ship.Implementations;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>Test double: flies in whatever direction the test sets, so humanisers get a known clean stick.</summary>
    public sealed class FlyDirection : ShipMoveBehaviour<NoState>
    {
        public Vector2 Direction = Vector2.right;

        protected override void Tick(in ShipPilotContext context, NoState state, ref MoveIntent move) =>
            move.Fly(Direction * 100f);
    }

    /// <summary>
    /// The movement harness: <see cref="ArriveTranslator"/>, the move-stick humanisers, <see cref="ReactionDelay"/>,
    /// skill, and the Move behaviours' intent. No physics; the ships are <see cref="FakeTrackable"/>s.
    /// </summary>
    public sealed class MovementHarnessTests
    {
        private const float k_Dt = 0.02f;

        private readonly List<Object> m_Created = new();
        private FakeTrackable m_Self;
        private FakeTrackable m_Target;
        private float m_Time;

        [SetUp]
        public void SetUp()
        {
            m_Self = Make<FakeTrackable>("Self");
            m_Target = Make<FakeTrackable>("Target");
            m_Time = 0f;
        }

        [TearDown]
        public void TearDown()
        {
            foreach (Object created in m_Created)
            {
                if (created != null)
                    Object.DestroyImmediate(created);
            }
            m_Created.Clear();
        }

        // ---- Skill ----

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

        // ---- Translator ----

        [Test]
        public void Translator_FarFromPoint_PushesStraightAtIt()
        {
            m_Target.At = new Vector2(0f, 50f);
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, m_Target);

            Vector2 stick = pilot.Translated.Move;
            Assert.That(stick.magnitude, Is.GreaterThan(0.9f));
            Assert.That(Vector2.Angle(stick, Vector2.up), Is.LessThan(1f));
        }

        [Test]
        public void Translator_InsideArriveRadius_ReleasesStickSoAssistBrakes()
        {
            m_Target.At = new Vector2(0f, 3f); // Chase stops 6 m short
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, m_Target);

            Assert.That(pilot.Translated.Move, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void Translator_FastAndClose_EasesOffToStopInTime()
        {
            m_Target.At = new Vector2(9f, 0f); // 3 m left before the 6 m follow distance
            m_Self.Moving = new Vector2(10f, 0f);
            m_Self.Heading = -90f; // nose along +X
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), Make<ArriveTranslator>("Arrive"));

            Step(pilot, m_Target);

            Assert.That(pilot.Translated.Move.x, Is.LessThan(0.5f), "should not keep pushing at full speed");
        }

        [Test]
        public void Translator_PassesFacingAndTriggerStraightThrough()
        {
            var face = Make<FaceMoveIntent>("Face");
            var fire = Make<AlwaysFire>("Fire");
            ShipPilotProfile profile = ShipPilotProfile.Create(
                new ShipPilotProfile.ChannelBinding { fallback = Make<ChaseTarget>("Chase") },
                new ShipPilotProfile.ChannelBinding { fallback = face },
                new ShipPilotProfile.ChannelBinding { fallback = fire },
                Make<ArriveTranslator>("Arrive"));
            m_Created.Add(profile);
            var pilot = new ShipPilot(profile, null, m_Self, new FakeKinematics(), null, 1);
            m_Target.At = new Vector2(30f, 0f);

            // Fallbacks start once their channel has had a decision.
            pilot.SetDecision(ShipChannel.Facing, BrainDecision.None);
            pilot.SetDecision(ShipChannel.Trigger, BrainDecision.None);
            Step(pilot, m_Target);

            Assert.That(pilot.Translated.PrimaryFire, Is.True);
            Assert.That(pilot.Translated.Aim.magnitude, Is.EqualTo(1f).Within(0.001f));
        }

        // ---- Humanisers ----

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
                Make<DirectTranslator>("Direct"), null, AllHumanisers());
            m_Created.Add(profile);
            var pilot = new ShipPilot(profile, null, m_Self, new FakeKinematics(), null, 1) { SkillOverride = 0f };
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
            m_Time = 0f;

            var sticks = new Vector2[120];
            for (int i = 0; i < sticks.Length; i++)
            {
                fly.Direction = Steering.FromHeading(i * 3f);
                Step(pilot, null);
                sticks[i] = pilot.Controls.Move;
            }
            return sticks;
        }

        // ---- Perception ----

        [Test]
        public void ReactionDelay_AtZeroSkill_SeesTheTargetLate()
        {
            var chase = Make<ChaseTarget>("Chase");
            ShipPilot pilot = Pilot(chase, null, perception: new ShipPerceptionFilter[] { Make<ReactionDelay>("Delay") });
            pilot.SkillOverride = 0f; // default max delay 0.25 s

            m_Target.At = new Vector2(0f, 20f);
            for (int i = 0; i < 20; i++)
                Step(pilot, m_Target);

            m_Target.At = new Vector2(20f, 20f);
            Step(pilot, m_Target);

            Assert.That(pilot.GetTarget(ShipChannel.Move).Perceived.Position, Is.EqualTo(new Vector2(0f, 20f)));
        }

        // ---- Move behaviours ----

        [Test]
        public void Chase_GoesToTarget_StoppingShortOfIt()
        {
            m_Target.At = new Vector2(10f, 10f);
            MoveIntent move = IntentOf(Make<ChaseTarget>("Chase"));

            Assert.That(move.Mode, Is.EqualTo(MoveMode.ToPoint));
            Assert.That(move.Point, Is.EqualTo(m_Target.At));
            Assert.That(move.ArriveRadius, Is.GreaterThan(0f));
        }

        [Test]
        public void TargetBehaviours_WithNoTarget_DoNothing()
        {
            ShipPilot pilot = Pilot(Make<ChaseTarget>("Chase"), null);

            Step(pilot, null);

            Assert.That(pilot.Intent.Move.IsSet, Is.False);
        }

        [Test]
        public void Intercept_LeadsAMovingTarget()
        {
            m_Target.At = new Vector2(0f, 20f);
            m_Target.Moving = new Vector2(8f, 0f);
            MoveIntent move = IntentOf(Make<InterceptTarget>("Intercept"));

            Assert.That(move.Point.x, Is.GreaterThan(m_Target.At.x));
        }

        [Test]
        public void HoldRange_TooClose_BacksOff()
        {
            m_Target.At = new Vector2(0f, 3f);
            MoveIntent move = IntentOf(Make<HoldRange>("HoldRange"));

            Assert.That(Vector2.Distance(move.Point, m_Target.At), Is.GreaterThan(3f));
            Assert.That(move.Point.y, Is.LessThan(0f), "backs away from the target, which is above us");
        }

        [Test]
        public void Strafe_OrbitsTowardTheTargetsTail()
        {
            // Target at the origin, nose up (+Y); we're off its left side, so we should swing down toward its tail.
            m_Self.At = new Vector2(-8f, 0f);
            m_Target.Heading = 0f;
            MoveIntent move = IntentOf(Make<StrafeTarget>("Strafe"));

            Assert.That(move.Point.y, Is.LessThan(0f));
        }

        [Test]
        public void Flank_InFrontOfItsGuns_SwingsWide()
        {
            m_Self.At = new Vector2(0f, 10f); // straight ahead of a target facing +Y
            MoveIntent move = IntentOf(Make<FlankTarget>("Flank"));

            Assert.That(Mathf.Abs(move.Point.x), Is.GreaterThan(5f));
        }

        [Test]
        public void Flank_BesideIt_HeadsForItsTail()
        {
            m_Self.At = new Vector2(10f, 0f);
            MoveIntent move = IntentOf(Make<FlankTarget>("Flank"));

            Assert.That(move.Point.y, Is.LessThan(0f));
            Assert.That(Mathf.Abs(move.Point.x), Is.LessThan(0.01f));
        }

        [Test]
        public void Ram_ChargesAtFullSpeed()
        {
            m_Target.At = new Vector2(0f, 10f);
            MoveIntent move = IntentOf(Make<RamTarget>("Ram"));

            Assert.That(move.Mode, Is.EqualTo(MoveMode.AtVelocity));
            Assert.That(move.Velocity.magnitude, Is.EqualTo(new FakeKinematics().TopSpeed).Within(0.01f));
            Assert.That(move.Velocity.y, Is.GreaterThan(0f));
        }

        [Test]
        public void Dodge_JinksAcrossTheLineOfFire()
        {
            m_Target.At = new Vector2(0f, 20f);
            MoveIntent move = IntentOf(Make<DodgeFire>("Dodge"));

            Vector2 toTarget = Vector2.up;
            float alongLine = Vector2.Dot(move.Velocity.normalized, toTarget);
            Assert.That(Mathf.Abs(alongLine), Is.LessThan(0.5f), "mostly sideways");
        }

        [Test]
        public void Search_GoesToWhereTheTargetWasLastSeen()
        {
            var contacts = new FakeContacts();
            contacts.Add(m_Target, visible: false, lastSeenAt: new Vector2(5f, 5f));
            m_Target.At = new Vector2(40f, 40f); // where it really is now
            ShipPilot pilot = Pilot(Make<SearchLastKnown>("Search"), null, contacts: contacts);

            Step(pilot, m_Target);

            Assert.That(pilot.Intent.Move.Point, Is.EqualTo(new Vector2(5f, 5f)));
        }

        [Test]
        public void Wander_PicksWaypointsNearWhereItStarted()
        {
            var wander = Make<Wander>("Wander");
            ShipPilot pilot = Pilot(wander, null);

            for (int i = 0; i < 10; i++)
            {
                Step(pilot, null);
                Assert.That(pilot.Intent.Move.Mode, Is.EqualTo(MoveMode.ToPoint));
                Assert.That(pilot.Intent.Move.Point.magnitude, Is.LessThanOrEqualTo(25.001f));
            }
        }

        // ---- Helpers ----

        private ShipHumaniser[] AllHumanisers() => new ShipHumaniser[]
        {
            Make<StickLatency>("Latency"), Make<StickSpring>("Spring"), Make<StickWander>("Wander"),
            Make<SloppyThrottle>("Sloppy")
        };

        /// <summary>A pilot whose Move channel always runs <paramref name="move"/> (as its fallback).</summary>
        private ShipPilot Pilot(ShipBehaviour move, ShipIntentTranslator translator,
            ShipPerceptionFilter[] perception = null, ShipHumaniser[] humanisers = null, uint seed = 7,
            IShipContactSource contacts = null)
        {
            ShipPilotProfile profile = ShipPilotProfile.Create(
                new ShipPilotProfile.ChannelBinding { fallback = move }, default, default, translator, perception,
                humanisers);
            m_Created.Add(profile);
            return new ShipPilot(profile, null, m_Self, new FakeKinematics(), null, seed, contacts);
        }

        /// <summary>One fixed step, with <paramref name="target"/> as the Move channel's target (or none).</summary>
        private void Step(ShipPilot pilot, Object target)
        {
            BrainDecision decision = target != null
                ? new BrainDecision(0, 0, null, target, "test", 1f, -1, 0f, m_Time, 0, false)
                : BrainDecision.None;
            pilot.SetDecision(ShipChannel.Move, decision);
            pilot.Tick(m_Time, k_Dt, null);
            m_Time += k_Dt;
        }

        private MoveIntent IntentOf(ShipBehaviour behaviour)
        {
            ShipPilot pilot = Pilot(behaviour, null);
            Step(pilot, m_Target);
            return pilot.Intent.Move;
        }

        private T Make<T>(string name) where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            m_Created.Add(created);
            return created;
        }
    }
}
