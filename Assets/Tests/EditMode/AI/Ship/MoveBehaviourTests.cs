using CQC.Game.AI.Ship.Implementations;
using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>The Move behaviours: where each one asks to fly. No physics, so wall probes are left to the PlayMode tests.</summary>
    public sealed class MoveBehaviourTests : PilotTestFixture
    {
        [Test]
        public void Chase_GoesToTarget_StoppingShortOfIt()
        {
            Target.At = new Vector2(10f, 10f);
            MoveIntent move = IntentOf(Make<ChaseTarget>("Chase"));

            Assert.That(move.Mode, Is.EqualTo(MoveMode.ToPoint));
            Assert.That(move.Point, Is.EqualTo(Target.At));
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
            Target.At = new Vector2(0f, 20f);
            Target.Moving = new Vector2(8f, 0f);
            MoveIntent move = IntentOf(Make<InterceptTarget>("Intercept"));

            Assert.That(move.Point.x, Is.GreaterThan(Target.At.x));
        }

        [Test]
        public void HoldRange_CirclesWhileAtRange()
        {
            // Already at the preferred range (12 m), straight above us: it should aim round the target, not sit still.
            Target.At = new Vector2(0f, 12f);
            ShipPilot pilot = Pilot(Make<HoldRange>("HoldRange"), null);

            Step(pilot, Target);

            Assert.That(Mathf.Abs(pilot.Intent.Move.Point.x), Is.GreaterThan(3f), "aims a spot round the target");
            Assert.That(pilot.Intent.Move.Urgency, Is.GreaterThan(0.3f), "keeps flying at range");
        }

        [Test]
        public void HoldRange_ReversesWhenBlocked()
        {
            // We never move (as if pinned against an asteroid), so it should turn round and circle the other way.
            Target.At = new Vector2(0f, 14.1f);
            ShipPilot pilot = Pilot(Make<HoldRange>("HoldRange"), null);

            Step(pilot, Target);
            float firstSide = Mathf.Sign(pilot.Intent.Move.Point.x);
            for (int i = 0; i < Mathf.CeilToInt(1.4f / k_Dt); i++)
                Step(pilot, Target);

            Assert.That(Mathf.Sign(pilot.Intent.Move.Point.x), Is.EqualTo(-firstSide), "circles the other way once blocked");
        }

        [Test]
        public void HoldRange_TooClose_BacksOff()
        {
            Target.At = new Vector2(0f, 3f);
            MoveIntent move = IntentOf(Make<HoldRange>("HoldRange"));

            Assert.That(Vector2.Distance(move.Point, Target.At), Is.GreaterThan(3f));
            Assert.That(move.Point.y, Is.LessThan(0f), "backs away from the target, which is above us");
        }

        [Test]
        public void Strafe_OrbitsTowardTheTargetsTail()
        {
            // Target at the origin, nose up (+Y); we're off its left side, so we should swing down toward its tail.
            Self.At = new Vector2(-8f, 0f);
            Target.Heading = 0f;
            MoveIntent move = IntentOf(Make<StrafeTarget>("Strafe"));

            Assert.That(move.Point.y, Is.LessThan(0f));
        }

        [Test]
        public void Flank_InFrontOfItsGuns_SwingsWide()
        {
            Self.At = new Vector2(0f, 10f); // straight ahead of a target facing +Y
            MoveIntent move = IntentOf(Make<FlankTarget>("Flank"));

            Assert.That(Mathf.Abs(move.Point.x), Is.GreaterThan(5f));
        }

        [Test]
        public void Flank_BesideIt_HeadsForItsTail()
        {
            Self.At = new Vector2(10f, 0f);
            MoveIntent move = IntentOf(Make<FlankTarget>("Flank"));

            Assert.That(move.Point.y, Is.LessThan(0f));
            Assert.That(Mathf.Abs(move.Point.x), Is.LessThan(0.01f));
        }

        [Test]
        public void Ram_ChargesAtFullSpeed()
        {
            Target.At = new Vector2(0f, 10f);
            MoveIntent move = IntentOf(Make<RamTarget>("Ram"));

            Assert.That(move.Mode, Is.EqualTo(MoveMode.AtVelocity));
            Assert.That(move.Velocity.magnitude, Is.EqualTo(new FakeKinematics().TopSpeed).Within(0.01f));
            Assert.That(move.Velocity.y, Is.GreaterThan(0f));
        }

        [Test]
        public void Dodge_JinksAcrossTheLineOfFire()
        {
            Target.At = new Vector2(0f, 20f);
            MoveIntent move = IntentOf(Make<DodgeFire>("Dodge"));

            Vector2 toTarget = Vector2.up;
            float alongLine = Vector2.Dot(move.Velocity.normalized, toTarget);
            Assert.That(Mathf.Abs(alongLine), Is.LessThan(0.5f), "mostly sideways");
        }

        [Test]
        public void Search_GoesToWhereTheTargetWasLastSeen()
        {
            var contacts = new FakeContacts();
            contacts.Add(Target, visible: false, lastSeenAt: new Vector2(5f, 5f));
            Target.At = new Vector2(40f, 40f); // where it really is now
            ShipPilot pilot = Pilot(Make<SearchLastKnown>("Search"), null, contacts: contacts);

            Step(pilot, Target);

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
    }
}
