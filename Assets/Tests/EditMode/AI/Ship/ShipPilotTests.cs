using System.Collections.Generic;
using System.Text.RegularExpressions;
using CQC.Game.Ship;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>The <see cref="ShipPilot"/> pipeline, driven by hand-made decisions with test-double stages.</summary>
    public sealed class ShipPilotTests
    {
        private const float k_Dt = 0.02f;

        private readonly List<Object> m_Created = new();
        private FakeTrackable m_Self;
        private DirectTranslator m_Translator;

        [SetUp]
        public void SetUp()
        {
            m_Self = Make<FakeTrackable>("Self");
            m_Translator = Make<DirectTranslator>("Translator");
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

        private T Make<T>(string name) where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            m_Created.Add(created);
            return created;
        }

        private static BrainDecision Decision(UtilityActionId action, Object target = null) =>
            new(0, 0, action, target, action != null ? action.name : "none", 1f, -1, 0f, 0f, 0, true);

        private ShipPilot CreatePilot(ShipPilotProfile.ChannelBinding move = default,
            ShipPerceptionFilter[] perception = null, ShipHumaniser[] humanisers = null, uint seed = 7,
            IShipContactSource contacts = null)
        {
            ShipPilotProfile profile = ShipPilotProfile.Create(move, default, default,
                new ShipIntentTranslator[] { m_Translator }, perception, humanisers);
            m_Created.Add(profile);
            return new ShipPilot(profile, null, m_Self, new FakeKinematics(), null, seed, contacts);
        }

        [Test]
        public void WinningBehaviour_EntersOnce_ThenTicksEveryStep()
        {
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot();

            for (int i = 0; i < 3; i++)
            {
                pilot.SetDecision(ShipChannel.Move, Decision(chase));
                pilot.Tick(i * k_Dt, k_Dt, null);
            }

            Assert.That(chase.LastState.Enters, Is.EqualTo(1));
            Assert.That(chase.LastState.Ticks, Is.EqualTo(3));
            Assert.That(pilot.GetActiveBehaviour(ShipChannel.Move), Is.SameAs(chase));
        }

        [Test]
        public void NewWinner_ExitsOldBehaviour_BeforeEnteringNew()
        {
            var log = new CallLog();
            var chase = Make<RecordingMove>("Chase");
            var flee = Make<RecordingMove>("Flee");
            chase.Log = flee.Log = log;
            ShipPilot pilot = CreatePilot();

            pilot.SetDecision(ShipChannel.Move, Decision(chase));
            pilot.Tick(0f, k_Dt, null);
            pilot.SetDecision(ShipChannel.Move, Decision(flee));
            pilot.Tick(k_Dt, k_Dt, null);

            Assert.That(log.Calls, Is.EqualTo(new[] { "Chase.Enter", "Chase.Exit", "Flee.Enter" }));
        }

        [Test]
        public void NewTarget_RestartsBehaviour_AndResetsPerception()
        {
            var chase = Make<RecordingMove>("Chase");
            var filter = Make<ShiftPerception>("Filter");
            var a = Make<FakeTrackable>("A");
            var b = Make<FakeTrackable>("B");
            ShipPilot pilot = CreatePilot(perception: new ShipPerceptionFilter[] { filter });

            pilot.SetDecision(ShipChannel.Move, Decision(chase, a));
            pilot.Tick(0f, k_Dt, null);
            pilot.SetDecision(ShipChannel.Move, Decision(chase, b));
            pilot.Tick(k_Dt, k_Dt, null);

            Assert.That(chase.LastState.Enters, Is.EqualTo(2));
            Assert.That(chase.LastState.Exits, Is.EqualTo(1));
            Assert.That(pilot.GetTarget(ShipChannel.Move).Source, Is.SameAs(b));
            Assert.That(pilot.GetTarget(ShipChannel.Move).NoticedAt, Is.EqualTo(k_Dt));
        }

        [Test]
        public void TwoPilotsSharingOneBehaviour_KeepSeparateState()
        {
            var chase = Make<RecordingMove>("Chase");
            ShipPilot first = CreatePilot();
            ShipPilot second = CreatePilot();

            first.SetDecision(ShipChannel.Move, Decision(chase));
            second.SetDecision(ShipChannel.Move, Decision(chase));
            first.Tick(0f, k_Dt, null);
            first.Tick(k_Dt, k_Dt, null);
            CountingState firstState = chase.LastState;
            second.Tick(0f, k_Dt, null);
            CountingState secondState = chase.LastState;

            Assert.That(secondState, Is.Not.SameAs(firstState));
            Assert.That(firstState.Ticks, Is.EqualTo(2));
            Assert.That(secondState.Ticks, Is.EqualTo(1));
        }

        [Test]
        public void ActionThatIsNotAShipBehaviour_RunsFallback_AndWarnsOnce()
        {
            var plainAction = Make<UtilityActionId>("Plain");
            var fallback = Make<RecordingMove>("Idle");
            ShipPilot pilot = CreatePilot(new ShipPilotProfile.ChannelBinding { fallback = fallback });

            LogAssert.Expect(LogType.Warning, new Regex("Plain isn't a ship behaviour"));
            pilot.SetDecision(ShipChannel.Move, Decision(plainAction));
            pilot.SetDecision(ShipChannel.Move, Decision(plainAction));
            pilot.Tick(0f, k_Dt, null);

            Assert.That(pilot.GetActiveBehaviour(ShipChannel.Move), Is.SameAs(fallback));
            LogAssert.NoUnexpectedReceived();
        }

        [Test]
        public void BehaviourOnTheWrongChannel_IsIgnored()
        {
            var facing = Make<FaceMoveIntent>("Face");
            ShipPilot pilot = CreatePilot();

            LogAssert.Expect(LogType.Warning, new Regex("is a Facing behaviour"));
            pilot.SetDecision(ShipChannel.Move, Decision(facing));
            ShipControls controls = pilot.Tick(0f, k_Dt, null);

            Assert.That(pilot.GetActiveBehaviour(ShipChannel.Move), Is.Null);
            Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
        }

        [Test]
        public void NoDecisions_GiveNeutralControls()
        {
            ShipPilot pilot = CreatePilot();

            ShipControls controls = pilot.Tick(0f, k_Dt, null);

            Assert.That(controls.Move, Is.EqualTo(Vector2.zero));
            Assert.That(controls.Aim, Is.EqualTo(Vector2.zero));
            Assert.That(controls.PrimaryFire, Is.False);
        }

        [Test]
        public void Channels_TickInOrder_SoFacingAndTriggerSeeEarlierIntent()
        {
            var target = Make<FakeTrackable>("Target");
            target.At = new Vector2(0f, 5f);
            var chase = Make<RecordingMove>("Chase");
            var face = Make<FaceMoveIntent>("Face");
            var fire = Make<AlwaysFire>("Fire");
            ShipPilot pilot = CreatePilot();

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.SetDecision(ShipChannel.Facing, Decision(face));
            pilot.SetDecision(ShipChannel.Trigger, Decision(fire));
            ShipControls controls = pilot.Tick(0f, k_Dt, null);

            Assert.That(face.SeenMove.Point, Is.EqualTo(new Vector2(0f, 5f)));
            Assert.That(controls.Aim, Is.EqualTo(new Vector2(0f, 5f)));
            Assert.That(controls.PrimaryFire, Is.True);
        }

        [Test]
        public void Humanisers_RunInOrder_OnTheTranslatorsOutput()
        {
            var log = new CallLog();
            var target = Make<FakeTrackable>("Target");
            target.At = Vector2.up;
            var face = Make<FaceMoveIntent>("Face");
            var chase = Make<RecordingMove>("Chase");
            var first = Make<OffsetHumaniser>("First");
            var second = Make<OffsetHumaniser>("Second");
            first.Log = second.Log = log;
            first.Offset = Vector2.right;
            ShipPilot pilot = CreatePilot(humanisers: new ShipHumaniser[] { first, second });

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.SetDecision(ShipChannel.Facing, Decision(face));
            ShipControls controls = pilot.Tick(0f, k_Dt, null);

            Assert.That(log.Calls, Is.EqualTo(new[] { "First", "Second" }));
            Assert.That(second.Received.Aim, Is.EqualTo(Vector2.up + Vector2.right), "second sees the first's output");
            Assert.That(second.Translated.Aim, Is.EqualTo(Vector2.up), "translated stays the clean output");
            Assert.That(controls.Aim, Is.EqualTo(Vector2.up + Vector2.right));
            Assert.That(pilot.Translated.Aim, Is.EqualTo(Vector2.up));
        }

        [Test]
        public void PerceptionFilters_ChangeWhatBehavioursSee_NotTheTruth()
        {
            var target = Make<FakeTrackable>("Target");
            target.At = new Vector2(3f, 0f);
            var filter = Make<ShiftPerception>("Late");
            filter.Shift = new Vector2(0f, 1f);
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot(perception: new ShipPerceptionFilter[] { filter });

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.Tick(0f, k_Dt, null);

            IPerceivedTarget seen = pilot.GetTarget(ShipChannel.Move);
            Assert.That(seen.Truth.Position, Is.EqualTo(new Vector2(3f, 0f)));
            Assert.That(seen.Perceived.Position, Is.EqualTo(new Vector2(3f, 1f)));
            Assert.That(pilot.Intent.Move.Point, Is.EqualTo(new Vector2(3f, 1f)));
            Assert.That(pilot.TryPerceive(target, out ShipSnapshot viaView), Is.True);
            Assert.That(viaView.Position, Is.EqualTo(new Vector2(3f, 1f)));
        }

        [Test]
        public void Context_CarriesDifficultyTimeAndSeededRandom()
        {
            var hard = Make<UtilityDifficulty>("Hard");
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot(seed: 42);

            pilot.SetDecision(ShipChannel.Move, Decision(chase));
            pilot.Tick(1.5f, k_Dt, hard);

            Assert.That(chase.LastContext.Difficulty, Is.SameAs(hard));
            Assert.That(chase.LastContext.Time, Is.EqualTo(1.5f));
            Assert.That(chase.LastContext.DeltaTime, Is.EqualTo(k_Dt));
            Assert.That(chase.LastContext.Random.Seed, Is.EqualTo(42u));
            Assert.That(chase.LastContext.Kinematics, Is.Not.Null);
        }

        [Test]
        public void SameSeed_GivesSameRandomSequence()
        {
            var a = new PilotRandom(99);
            var b = new PilotRandom(99);

            for (int i = 0; i < 5; i++)
                Assert.That(a.Value(), Is.EqualTo(b.Value()));
        }

        [Test]
        public void MoveStick_IsClampedToUnitLength()
        {
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot();

            pilot.SetDecision(ShipChannel.Move, Decision(chase));
            ShipControls controls = pilot.Tick(0f, k_Dt, null);

            Assert.That(controls.Move.magnitude, Is.EqualTo(1f).Within(1e-5f));
        }

        [Test]
        public void Stop_ExitsRunningBehaviours_AndRestartReenters()
        {
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot();

            pilot.SetDecision(ShipChannel.Move, Decision(chase));
            pilot.Tick(0f, k_Dt, null);
            pilot.Stop();

            Assert.That(chase.LastState.Exits, Is.EqualTo(1));
            Assert.That(pilot.Controls.Move, Is.EqualTo(Vector2.zero));

            pilot.SetDecision(ShipChannel.Move, Decision(chase));
            pilot.Tick(k_Dt, k_Dt, null);

            Assert.That(chase.LastState.Enters, Is.EqualTo(2));
        }

        [Test]
        public void LostTarget_IsNotPerceived()
        {
            var target = Make<FakeTrackable>("Target");
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot();

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.Tick(0f, k_Dt, null);
            target.Alive = false;
            pilot.Tick(k_Dt, k_Dt, null);

            Assert.That(chase.LastContext.HasTarget, Is.False);
        }

        [Test]
        public void Contacts_VisibleTarget_IsPerceivedLive()
        {
            var target = Make<FakeTrackable>("Target");
            target.At = new Vector2(3f, 0f);
            var contacts = new FakeContacts();
            contacts.Add(target, visible: true, lastSeenAt: new Vector2(1f, 1f));
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot(contacts: contacts);

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.Tick(0f, k_Dt, null);

            Assert.That(pilot.GetTarget(ShipChannel.Move).Perceived.Position, Is.EqualTo(new Vector2(3f, 0f)));
        }

        [Test]
        public void Contacts_RememberedTarget_IsPerceivedWhereLastSeen()
        {
            var target = Make<FakeTrackable>("Target");
            target.At = new Vector2(3f, 0f);
            var contacts = new FakeContacts();
            contacts.Add(target, visible: false, lastSeenAt: new Vector2(1f, 1f));
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot(contacts: contacts);

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.Tick(0f, k_Dt, null);

            IPerceivedTarget seen = pilot.GetTarget(ShipChannel.Move);
            Assert.That(seen.Perceived.Position, Is.EqualTo(new Vector2(1f, 1f)));
            Assert.That(seen.Truth.Position, Is.EqualTo(new Vector2(3f, 0f)));
            Assert.That(pilot.TryPerceive(target, out ShipSnapshot viaView), Is.True);
            Assert.That(viaView.Position, Is.EqualTo(new Vector2(1f, 1f)));
        }

        [Test]
        public void Contacts_UnknownTarget_IsNotPerceived_EvenThroughFilters()
        {
            var target = Make<FakeTrackable>("Target");
            var filter = Make<ShiftPerception>("Late");
            var chase = Make<RecordingMove>("Chase");
            ShipPilot pilot = CreatePilot(perception: new ShipPerceptionFilter[] { filter }, contacts: new FakeContacts());

            pilot.SetDecision(ShipChannel.Move, Decision(chase, target));
            pilot.Tick(0f, k_Dt, null);

            Assert.That(chase.LastContext.HasTarget, Is.False);
            Assert.That(pilot.TryPerceive(target, out _), Is.False);
            Assert.That(pilot.TryPerceive(Make<FakeTrackable>("Stranger"), out _), Is.False);
        }
    }
}
