using System.Collections.Generic;
using CQC.Game.AI.Ship.Implementations;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Ship;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    /// <summary>
    /// Shared setup for tests that fly a <see cref="ShipPilot"/> by hand: two <see cref="FakeTrackable"/> ships
    /// (<see cref="Self"/> at the origin and <see cref="Target"/>), a pilot builder and a fixed-step clock. Every
    /// ScriptableObject made with <see cref="Make{T}"/> is destroyed after each test.
    /// </summary>
    public abstract class PilotTestFixture
    {
        protected const float k_Dt = 0.02f;

        protected readonly List<Object> Created = new();
        protected FakeTrackable Self;
        protected FakeTrackable Target;
        private float m_Time;

        [SetUp]
        public void SetUpShips()
        {
            Self = Make<FakeTrackable>("Self");
            Target = Make<FakeTrackable>("Target");
            m_Time = 0f;
        }

        [TearDown]
        public void DestroyCreated()
        {
            foreach (Object created in Created)
            {
                if (created != null)
                    Object.DestroyImmediate(created);
            }
            Created.Clear();
        }

        /// <summary>A pilot whose Move channel always runs <paramref name="move"/> (as its fallback).</summary>
        protected ShipPilot Pilot(ShipBehaviour move, ShipIntentTranslator translator,
            ShipPerceptionFilter[] perception = null, ShipHumaniser[] humanisers = null, uint seed = 7,
            IShipContactSource contacts = null)
        {
            ShipPilotProfile profile = ShipPilotProfile.Create(
                new ShipPilotProfile.ChannelBinding { fallback = move }, default, default, Translators(translator),
                perception, humanisers);
            Created.Add(profile);
            return new ShipPilot(profile, null, Self, new FakeKinematics(), null, seed, contacts);
        }

        /// <summary>
        /// A pilot that runs <paramref name="move"/>, <paramref name="facing"/> and <paramref name="trigger"/> as
        /// fallbacks, with <paramref name="armament"/> as its guns. Every channel is started.
        /// </summary>
        protected ShipPilot FullPilot(ShipBehaviour move, ShipBehaviour facing, ShipBehaviour trigger,
            ShipIntentTranslator[] translators, ShipHumaniser[] humanisers = null, IShipArmament armament = null,
            uint seed = 7)
        {
            ShipPilotProfile profile = ShipPilotProfile.Create(
                new ShipPilotProfile.ChannelBinding { fallback = move },
                new ShipPilotProfile.ChannelBinding { fallback = facing },
                new ShipPilotProfile.ChannelBinding { fallback = trigger },
                translators, null, humanisers);
            Created.Add(profile);
            var pilot = new ShipPilot(profile, null, Self, new FakeKinematics(), armament, seed);

            // Fallbacks start once their channel has had a decision.
            pilot.SetDecision(ShipChannel.Facing, BrainDecision.None);
            pilot.SetDecision(ShipChannel.Trigger, BrainDecision.None);
            return pilot;
        }

        /// <summary>One fixed step with <paramref name="target"/> as the Move and Facing channels' target.</summary>
        protected void StepFacing(ShipPilot pilot, Object target)
        {
            BrainDecision decision = target != null
                ? new BrainDecision(0, 0, null, target, "test", 1f, -1, 0f, m_Time, 0, false)
                : BrainDecision.None;
            pilot.SetDecision(ShipChannel.Facing, decision);
            Step(pilot, target);
        }

        protected static ShipIntentTranslator[] Translators(params ShipIntentTranslator[] translators)
        {
            // A single null argument arrives as a null array, not an array holding null.
            if (translators == null)
                return System.Array.Empty<ShipIntentTranslator>();

            int count = 0;
            foreach (ShipIntentTranslator translator in translators)
            {
                if (translator != null)
                    count++;
            }

            var kept = new ShipIntentTranslator[count];
            int next = 0;
            foreach (ShipIntentTranslator translator in translators)
            {
                if (translator != null)
                    kept[next++] = translator;
            }
            return kept;
        }

        /// <summary>One fixed step, with <paramref name="target"/> as the Move channel's target (or none).</summary>
        protected void Step(ShipPilot pilot, Object target)
        {
            BrainDecision decision = target != null
                ? new BrainDecision(0, 0, null, target, "test", 1f, -1, 0f, m_Time, 0, false)
                : BrainDecision.None;
            pilot.SetDecision(ShipChannel.Move, decision);
            pilot.Tick(m_Time, k_Dt, null);
            m_Time += k_Dt;
        }

        /// <summary>Starts the clock again from 0 (for runs that must match step for step).</summary>
        protected void ResetClock() => m_Time = 0f;

        /// <summary>The move intent <paramref name="behaviour"/> writes on its first tick against <see cref="Target"/>.</summary>
        protected MoveIntent IntentOf(ShipBehaviour behaviour)
        {
            ShipPilot pilot = Pilot(behaviour, null);
            Step(pilot, Target);
            return pilot.Intent.Move;
        }

        /// <summary>Every move-stick humaniser, in the preview profile's order.</summary>
        protected ShipHumaniser[] AllHumanisers() => new ShipHumaniser[]
        {
            Make<StickLatency>("Latency"), Make<StickSpring>("Spring"), Make<StickWander>("Wander"),
            Make<SloppyThrottle>("Sloppy")
        };

        protected T Make<T>(string name) where T : ScriptableObject
        {
            var created = ScriptableObject.CreateInstance<T>();
            created.name = name;
            Created.Add(created);
            return created;
        }
    }
}
