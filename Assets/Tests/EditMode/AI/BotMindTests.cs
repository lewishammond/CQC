using System;
using NUnit.Framework;
using UnityEngine;

namespace CQC.Game.AI.Tests
{
    public class BotMindTests
    {
        [Serializable]
        private sealed class FixedInput : BotInput
        {
            public float Value;

            public override float Evaluate(BotContext bot) => Value;
        }

        [Serializable]
        private sealed class RecordingAction : BotAction
        {
            public int Entered;
            public int Ticked;
            public int Exited;
            public int LastTarget;

            public override void Enter(BotContext bot) => Entered++;

            public override void Tick(BotContext bot)
            {
                Ticked++;
                LastTarget = bot.Target.AgentId;
            }

            public override void Exit(BotContext bot) => Exited++;

            // Keep the same instance so the test can read it.
            public override BotAction CloneForAgent() => this;
        }

        private BotContext context;
        private BotMind mind;
        private BotBrain brain;

        [SetUp]
        public void SetUp()
        {
            context = new BotContext(null) {
                World = new BotWorld(),
                Skill = BotSkill.Perfect,
            };
            context.Seed(1);
            mind = new BotMind(context);
        }

        [TearDown]
        public void TearDown()
        {
            if (brain != null)
                UnityEngine.Object.DestroyImmediate(brain);
        }

        private void Use(BotBrain built)
        {
            brain = built;
            context.Brain = built;
            context.ParameterValues = BotAgent.ResolveParameters(built, null);
            mind.SetBrain(built);
        }

        private void ThinkAt(float time)
        {
            context.Time = time;
            mind.Think();
        }

        [Test]
        public void Think_PicksHighestScoringAction()
        {
            var low = new FixedInput { Value = 0.3f };
            var high = new FixedInput { Value = 0.8f };
            var builder = new BotBrainBuilder();
            builder.Action("Low", BotChannel.Movement, TargetKind.None, new RecordingAction()).Consider("v", builder.Input(low));
            builder.Action("High", BotChannel.Movement, TargetKind.None, new RecordingAction()).Consider("v", builder.Input(high));
            Use(builder.Build());

            ThinkAt(0f);

            Assert.AreEqual("High", brain.Actions[mind.GetChannel(BotChannel.Movement).Current].Name);
        }

        [Test]
        public void Think_MomentumKeepsCurrentActionAgainstSlightlyBetterOne()
        {
            var first = new FixedInput { Value = 0.6f };
            var second = new FixedInput { Value = 0.5f };
            var builder = new BotBrainBuilder();
            builder.Action("First", BotChannel.Movement, TargetKind.None, new RecordingAction()).Momentum(0.25f)
                .Consider("v", builder.Input(first));
            builder.Action("Second", BotChannel.Movement, TargetKind.None, new RecordingAction())
                .Consider("v", builder.Input(second));
            Use(builder.Build());
            ThinkAt(0f);

            second.Value = 0.7f;
            ThinkAt(1f);
            Assert.AreEqual("First", brain.Actions[mind.GetChannel(BotChannel.Movement).Current].Name);

            second.Value = 0.9f;
            ThinkAt(2f);
            Assert.AreEqual("Second", brain.Actions[mind.GetChannel(BotChannel.Movement).Current].Name);
        }

        [Test]
        public void Think_MinCommitTimeHoldsActionUntilItExpires()
        {
            var first = new FixedInput { Value = 0.6f };
            var second = new FixedInput { Value = 0.1f };
            var builder = new BotBrainBuilder();
            builder.Action("First", BotChannel.Movement, TargetKind.None, new RecordingAction()).Momentum(0f).MinCommitTime(2f)
                .Consider("v", builder.Input(first));
            builder.Action("Second", BotChannel.Movement, TargetKind.None, new RecordingAction())
                .Consider("v", builder.Input(second));
            Use(builder.Build());
            ThinkAt(0f);

            second.Value = 1f;
            ThinkAt(1f);
            Assert.AreEqual("First", brain.Actions[mind.GetChannel(BotChannel.Movement).Current].Name);

            ThinkAt(2.5f);
            Assert.AreEqual("Second", brain.Actions[mind.GetChannel(BotChannel.Movement).Current].Name);
        }

        [Test]
        public void Think_ZeroScoreMeansNothingRuns()
        {
            var input = new FixedInput { Value = 0f };
            var builder = new BotBrainBuilder();
            builder.Action("Only", BotChannel.Weapons, TargetKind.None, new RecordingAction()).Consider("v", builder.Input(input));
            Use(builder.Build());

            ThinkAt(0f);

            Assert.AreEqual(-1, mind.GetChannel(BotChannel.Weapons).Current);
        }

        [Test]
        public void Think_ScoresEachKnownEnemyAndPicksClosest()
        {
            var builder = new BotBrainBuilder();
            var distance = builder.Input(new Inputs.DistanceInput { Range = 100f });
            var action = new RecordingAction();
            builder.Action("Pick", BotChannel.Targeting, TargetKind.Ship, action)
                .Consider("close", distance, new ResponseCurve { Type = ResponseCurveType.Linear, Slope = 1f, Exponent = 1f, Invert = true });
            Use(builder.Build());
            See(id: 5, position: new Vector2(50f, 0f));
            See(id: 9, position: new Vector2(10f, 0f));

            ThinkAt(0f);

            var channel = mind.GetChannel(BotChannel.Targeting);
            Assert.AreEqual(9, channel.Target.AgentId);
            Assert.AreEqual(2, channel.Trace.OptionCount);
        }

        [Test]
        public void Think_EnemyNotKnownUntilReactionTimePasses()
        {
            var builder = new BotBrainBuilder();
            builder.Action("Pick", BotChannel.Targeting, TargetKind.Ship, new RecordingAction());
            Use(builder.Build());
            context.Memory.See(new AgentData { Id = 3, Alive = true, Position = Vector2.one }, AgentRelation.Hostile, 0f, 0.5f);

            ThinkAt(0.2f);
            Assert.AreEqual(-1, mind.GetChannel(BotChannel.Targeting).Current);

            ThinkAt(0.6f);
            Assert.AreEqual(3, mind.GetChannel(BotChannel.Targeting).Target.AgentId);
        }

        [Test]
        public void Switching_CallsExitThenEnter()
        {
            var a = new RecordingAction();
            var b = new RecordingAction();
            var input = new FixedInput { Value = 1f };
            var builder = new BotBrainBuilder();
            builder.Action("A", BotChannel.Movement, TargetKind.None, a).Momentum(0f).Consider("v", builder.Input(input));
            builder.Action("B", BotChannel.Movement, TargetKind.None, b).Weight(0.5f);
            Use(builder.Build());
            ThinkAt(0f);

            input.Value = 0f;
            ThinkAt(1f);

            Assert.AreEqual(1, a.Entered);
            Assert.AreEqual(1, a.Exited);
            Assert.AreEqual(1, b.Entered);
            Assert.AreEqual(0, b.Exited);
        }

        [Test]
        public void Parameters_DifficultyOverrideReplacesDefault()
        {
            var builder = new BotBrainBuilder();
            var range = builder.Parameter("PreferredRange", 10f);
            var action = new Actions.ChaseAction { Distance = builder.Bind(range) };
            builder.Action("Chase", BotChannel.Movement, TargetKind.CurrentTarget, action);
            Use(builder.Build());

            context.ParameterValues = BotAgent.ResolveParameters(brain, new[] { new BrainParameterOverride("PreferredRange", 25f) });

            Assert.AreEqual(25f, context.Get(action.Distance));
        }

        [Test]
        public void Formula_WiresInputsIntoConsideration()
        {
            var builder = new BotBrainBuilder();
            var a = builder.Input(new FixedInput { Value = 0.2f });
            var b = builder.Input(new FixedInput { Value = 0.3f });
            builder.Action("Sum", BotChannel.Movement, TargetKind.None, new RecordingAction())
                .Consider("sum", builder.Formula("a + b", ("a", a), ("b", b)));
            Use(builder.Build());

            ThinkAt(0f);

            var trace = mind.GetChannel(BotChannel.Movement).Trace;
            Assert.AreEqual(0.5f, trace.GetConsideration(0).Input, 1e-5f);
        }

        [Test]
        public void ThinkAndTick_DoNotAllocateOnceWarm()
        {
            var builder = new BotBrainBuilder();
            var distance = builder.Input(new Inputs.DistanceInput());
            builder.Action("Pick", BotChannel.Targeting, TargetKind.Ship, new Actions.SelectTargetAction()).Consider("d", distance);
            builder.Action("Chase", BotChannel.Movement, TargetKind.CurrentTarget, new Actions.ChaseAction()).Consider("d", distance);
            builder.Action("Shoot", BotChannel.Weapons, TargetKind.CurrentTarget, new Actions.FirePrimaryAction());
            Use(builder.Build());
            for (int i = 1; i <= 8; i++)
                See(i, new Vector2(i * 3f, 0f));
            ThinkAt(0f);
            context.Intent.BeginStep(0f);
            mind.TickActions();

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 1; i < 200; i++) {
                ThinkAt(i * 0.1f);
                context.Intent.BeginStep(i * 0.1f);
                mind.TickActions();
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            Assert.AreEqual(0, allocated);
        }

        private void See(int id, Vector2 position) =>
            context.Memory.See(new AgentData { Id = id, Alive = true, Position = position, Radius = 1f }, AgentRelation.Hostile, 0f, 0f);
    }
}
