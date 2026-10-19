using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>
    /// Everything an input or action can read about the bot and its situation. One per bot, reused; never store it.
    /// </summary>
    public sealed class BotContext
    {
        private BotRandom random;

        internal BotContext(BotAgent agent)
        {
            Agent = agent;
        }

        public BotAgent Agent { get; }
        public BotWorld World { get; internal set; }
        public BotBrain Brain { get; internal set; }
        public BotSkill Skill { get; internal set; }
        public BotMemory Memory { get; } = new();
        public BotBlackboard Blackboard { get; } = new();
        public BotIntent Intent { get; } = new();
        /// <summary>Wall distances around the ship, refreshed while flying.</summary>
        public SteeringSensor Sensor { get; } = new();

        /// <summary>This bot's own ship, as of this physics step.</summary>
        public AgentData Self;
        /// <summary>The target being scored (while deciding) or acted on (while flying).</summary>
        public BotTarget Target;
        public float Time { get; internal set; }
        public float DeltaTime { get; internal set; }
        /// <summary>The channel being decided or flown.</summary>
        public BotChannel Channel { get; internal set; }
        /// <summary>Seconds the current channel's action has been running (0 while scoring something else).</summary>
        public float TimeInAction { get; internal set; }
        /// <summary>Whether the option being scored is the one already running (same action and target).</summary>
        public bool IsCurrentOption { get; internal set; }

        public ShipMovement Movement { get; internal set; }
        public ShipHealth Health { get; internal set; }
        public ShipShooting Shooting { get; internal set; }
        public ShipMechanics Mechanics { get; internal set; }

        internal float[] ParameterValues = System.Array.Empty<float>();

        public ref BotRandom Random => ref random;

        internal void Seed(uint seed) => random = new BotRandom(seed);

        /// <summary>The value of <paramref name="param"/>: its typed-in number, or whatever is wired to it.</summary>
        public float Get(BotParam param)
        {
            if (!param.IsWired || Brain == null)
                return param.Value;
            var env = new BrainEnvironment(this);
            return Brain.RunProgram(param.ProgramIndex, ref env);
        }

        /// <summary>Graph variable <paramref name="index"/> after difficulty overrides.</summary>
        public float Parameter(int index) =>
            index >= 0 && index < ParameterValues.Length ? ParameterValues[index] : 0f;

        /// <summary>The memory record for <see cref="Target"/>, or -1.</summary>
        public int TargetMemoryIndex => Target.IsShip ? Memory.IndexOf(Target.AgentId) : -1;

        /// <summary>Distance from the bot to <see cref="Target"/> (0 without a target).</summary>
        public float DistanceToTarget => Target.IsValid ? Vector2.Distance(Self.Position, Target.Position) : 0f;

        /// <summary>Builds a ship target from memory record <paramref name="memoryIndex"/>.</summary>
        public BotTarget ShipTarget(int memoryIndex)
        {
            ref var record = ref Memory[memoryIndex];
            return new BotTarget {
                Kind = TargetKind.Ship,
                AgentId = record.AgentId,
                Position = record.EstimatePosition(Time),
                Velocity = record.LastVelocity,
                Radius = record.Radius,
            };
        }

        public static BotTarget PointTarget(PointOfInterest point) => new() {
            Kind = TargetKind.Point,
            Point = point,
            Position = point.Position,
            Radius = point.Radius,
        };
    }

    /// <summary>Lets brain programs read a bot's inputs, parameters and curves.</summary>
    internal struct BrainEnvironment : IUtilityEnvironment
    {
        private readonly BotContext bot;

        public BrainEnvironment(BotContext bot)
        {
            this.bot = bot;
        }

        public float ReadInput(int index) => bot.Brain.GetInput(index).Evaluate(bot);

        public float ReadParameter(int index) => bot.Parameter(index);

        public float EvaluateCurve(int index, float x) => bot.Brain.EvaluateCurve(index, x);
    }
}
