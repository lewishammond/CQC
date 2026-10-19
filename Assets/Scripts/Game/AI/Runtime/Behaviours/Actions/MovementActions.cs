using System;
using UnityEngine;

namespace CQC.Game.AI.Actions
{
    [Serializable]
    [BotAction("move.wander", "Wander", BotChannel.Movement,
        "Cruises between random spots near where I started wandering. Good for 'nothing to do'.")]
    public sealed class WanderAction : BotAction
    {
        [Tooltip("How far from the starting spot to wander.")]
        public BotParam Radius = 20f;
        [Tooltip("Share of top speed to cruise at (0..1).")]
        public BotParam Throttle = 0.6f;
        [Tooltip("Seconds before picking a new spot even if I haven't reached it.")]
        public BotParam MaxLegTime = 6f;

        [NonSerialized] private Vector2 centre;
        [NonSerialized] private Vector2 goal;
        [NonSerialized] private float legEndTime;

        public override void Enter(BotContext bot)
        {
            centre = bot.Self.Position;
            PickGoal(bot);
        }

        public override void Tick(BotContext bot)
        {
            if (bot.Time >= legEndTime || (goal - bot.Self.Position).sqrMagnitude < 4f)
                PickGoal(bot);
            bot.Intent.Move = new MoveIntent { Mode = MoveMode.Arrive, Point = goal, Throttle = bot.Get(Throttle) };
        }

        private void PickGoal(BotContext bot)
        {
            float radius = Mathf.Max(1f, bot.Get(Radius));
            float angle = bot.Random.Range(0f, 2f * Mathf.PI);
            float distance = radius * Mathf.Sqrt(bot.Random.NextFloat());
            goal = centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * distance;
            legEndTime = bot.Time + Mathf.Max(0.5f, bot.Get(MaxLegTime));
        }
    }

    [Serializable]
    [BotAction("move.chase", "Chase", BotChannel.Movement,
        "Flies at the target, slowing down to stop 'Distance' away from it.", Targets = TargetKind.CurrentTarget)]
    public sealed class ChaseAction : BotAction
    {
        [Tooltip("How far from the target to stop.")]
        public BotParam Distance = 10f;
        [Tooltip("Share of top speed (0..1).")]
        public BotParam Throttle = 1f;

        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return;
            bot.Intent.Move = new MoveIntent {
                Mode = MoveMode.Arrive,
                Point = bot.Target.Position,
                Range = bot.Get(Distance),
                Throttle = bot.Get(Throttle),
            };
            bot.Intent.Facing = new AimIntent { Mode = AimMode.Point, Point = bot.Target.Position };
        }
    }

    [Serializable]
    [BotAction("move.orbit", "Circle Strafe", BotChannel.Movement,
        "Circles the target at 'Distance', switching direction now and then so it's harder to hit.",
        Targets = TargetKind.CurrentTarget)]
    public sealed class OrbitAction : BotAction
    {
        [Tooltip("How far from the target to circle.")]
        public BotParam Distance = 12f;
        [Tooltip("Share of top speed (0..1).")]
        public BotParam Throttle = 0.8f;
        [Tooltip("Average seconds between direction changes (0 = never).")]
        public BotParam SwitchEvery = 3f;

        [NonSerialized] private bool clockwise;
        [NonSerialized] private float switchAt;

        public override void Enter(BotContext bot)
        {
            clockwise = bot.Random.NextFloat() < 0.5f;
            ScheduleSwitch(bot);
        }

        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return;
            if (bot.Time >= switchAt) {
                clockwise = !clockwise;
                ScheduleSwitch(bot);
            }
            bot.Intent.Move = new MoveIntent {
                Mode = MoveMode.Orbit,
                Point = bot.Target.Position,
                Range = bot.Get(Distance),
                Clockwise = clockwise,
                Throttle = bot.Get(Throttle),
            };
            bot.Intent.Facing = new AimIntent { Mode = AimMode.Point, Point = bot.Target.Position };
        }

        private void ScheduleSwitch(BotContext bot)
        {
            float every = bot.Get(SwitchEvery);
            switchAt = every > 0f ? bot.Time + every * bot.Random.Range(0.5f, 1.5f) : float.PositiveInfinity;
        }
    }

    [Serializable]
    [BotAction("move.evade", "Run Away", BotChannel.Movement,
        "Flies away from the target, jinking side to side so it's harder to hit.", Targets = TargetKind.CurrentTarget)]
    public sealed class EvadeAction : BotAction
    {
        [Tooltip("How hard to jink sideways (0 = straight line, 1 = very twisty).")]
        public BotParam Jink = 0.5f;
        [Tooltip("Seconds per jink.")]
        public BotParam JinkTime = 0.8f;

        [NonSerialized] private float side = 1f;
        [NonSerialized] private float flipAt;

        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return;
            if (bot.Time >= flipAt) {
                side = -side;
                flipAt = bot.Time + Mathf.Max(0.1f, bot.Get(JinkTime)) * bot.Random.Range(0.6f, 1.4f);
            }
            var away = bot.Self.Position - bot.Target.Position;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : bot.Self.Forward;
            var sideways = new Vector2(-away.y, away.x) * side;
            float top = bot.Movement != null ? bot.Movement.TopSpeed : 12f;
            bot.Intent.Move = new MoveIntent {
                Mode = MoveMode.Velocity,
                Velocity = (away + sideways * Mathf.Clamp01(bot.Get(Jink))).normalized * top,
            };
        }
    }

    [Serializable]
    [BotAction("move.investigate", "Search Last Seen", BotChannel.Movement,
        "Flies to where the target was last seen (or where it was heading), to find it again.",
        Targets = TargetKind.CurrentTarget)]
    public sealed class InvestigateAction : BotAction
    {
        [Tooltip("Share of top speed (0..1).")]
        public BotParam Throttle = 0.8f;

        public override void Tick(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            if (index < 0)
                return;
            bot.Intent.Move = new MoveIntent {
                Mode = MoveMode.Arrive,
                Point = bot.Memory[index].EstimatePosition(bot.Time),
                Throttle = bot.Get(Throttle),
            };
        }
    }

    [Serializable]
    [BotAction("move.go-to-point", "Go To Point", BotChannel.Movement,
        "Flies to a point of interest and stays there. Scored once per point (optionally only points of 'Point Kind').",
        Targets = TargetKind.Point)]
    public sealed class GoToPointAction : BotAction
    {
        [Tooltip("Share of top speed (0..1).")]
        public BotParam Throttle = 1f;

        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return;
            bot.Intent.Move = new MoveIntent {
                Mode = MoveMode.Arrive,
                Point = bot.Target.Position,
                Range = bot.Target.Radius * 0.5f,
                Throttle = bot.Get(Throttle),
            };
        }
    }

    [Serializable]
    [BotAction("move.hold", "Stay Put", BotChannel.Movement, "Brakes to a stop and stays where I am.")]
    public sealed class HoldPositionAction : BotAction
    {
        [NonSerialized] private Vector2 spot;

        public override void Enter(BotContext bot) => spot = bot.Self.Position;

        public override void Tick(BotContext bot) =>
            bot.Intent.Move = new MoveIntent { Mode = MoveMode.Arrive, Point = spot, Throttle = 0.5f };
    }
}
