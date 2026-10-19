using System;
using CQC.Game.Weapons;
using UnityEngine;

namespace CQC.Game.AI.Inputs
{
    [Serializable]
    [BotInput("target.distance", "Distance", "Target",
        "How far away the target is: 0 = right here, 1 = 'Range' or further.", Scope = InputScope.AnyTarget)]
    public sealed class DistanceInput : BotInput
    {
        [Tooltip("Distance that counts as 'far'.")]
        public BotParam Range = 30f;

        public override float Evaluate(BotContext bot) =>
            bot.Target.IsValid ? InputMath.Ratio(bot.DistanceToTarget, bot.Get(Range)) : 1f;
    }

    [Serializable]
    [BotInput("target.visible", "Can See It", "Target", "1 if I can see the target ship right now, else 0.",
        Scope = InputScope.Ship)]
    public sealed class VisibleInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            return index >= 0 && bot.Memory[index].Visible ? 1f : 0f;
        }
    }

    [Serializable]
    [BotInput("target.since-seen", "Time Since Seen", "Target",
        "How long since I last saw the target: 0 = I can see it, 1 = 'Window' seconds or more.", Scope = InputScope.Ship)]
    public sealed class TimeSinceSeenInput : BotInput
    {
        [Tooltip("Seconds that count as 'a long time'.")]
        public BotParam Window = 4f;

        public override float Evaluate(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            return index >= 0 ? InputMath.Ratio(bot.Time - bot.Memory[index].LastSeen, bot.Get(Window)) : 1f;
        }
    }

    [Serializable]
    [BotInput("target.confidence", "How Sure I Am", "Target",
        "How sure I am where the target is: 1 = I can see it, falling to 0 as I forget it.", Scope = InputScope.Ship)]
    public sealed class ConfidenceInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            return index >= 0 ? bot.Memory.Confidence(index, bot.Time, bot.Skill.MemorySpan) : 0f;
        }
    }

    [Serializable]
    [BotInput("target.health", "Its Health", "Target", "How healthy the target ship looked last time I saw it: 1 = full.",
        Scope = InputScope.Ship)]
    public sealed class TargetHealthInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            return index >= 0 ? bot.Memory[index].Health01 : 0f;
        }
    }

    [Serializable]
    [BotInput("target.bearing", "Off My Nose", "Target",
        "How far the target is from where I'm pointing: 0 = dead ahead, 1 = right behind me.", Scope = InputScope.AnyTarget)]
    public sealed class BearingInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return 1f;
            var offset = bot.Target.Position - bot.Self.Position;
            return offset.sqrMagnitude > 0.0001f ? Vector2.Angle(bot.Self.Forward, offset) / 180f : 0f;
        }
    }

    [Serializable]
    [BotInput("target.facing-me", "It's Pointing At Me", "Target",
        "How directly the target ship is pointing at me: 1 = right at me, 0 = straight away. 0 when I can't see it.",
        Scope = InputScope.Ship)]
    public sealed class FacingMeInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            int index = bot.TargetMemoryIndex;
            if (index < 0 || !bot.Memory[index].Visible || !bot.World.TryGetAgent(bot.Target.AgentId, out var other))
                return 0f;
            var toMe = bot.Self.Position - other.Position;
            return toMe.sqrMagnitude > 0.0001f ? 1f - Vector2.Angle(other.Forward, toMe) / 180f : 1f;
        }
    }

    [Serializable]
    [BotInput("target.closing", "Closing Speed", "Target",
        "How fast we're getting closer: 0.5 = holding distance, 1 = closing at 'Speed' or faster, 0 = separating that fast.",
        Scope = InputScope.AnyTarget)]
    public sealed class ClosingSpeedInput : BotInput
    {
        [Tooltip("Closing speed that counts as 'fast'.")]
        public BotParam Speed = 15f;

        public override float Evaluate(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return 0.5f;
            var offset = bot.Target.Position - bot.Self.Position;
            float distance = offset.magnitude;
            if (distance < 0.001f)
                return 0.5f;
            float closing = Vector2.Dot(bot.Self.Velocity - bot.Target.Velocity, offset / distance);
            float range = Mathf.Max(0.01f, bot.Get(Speed));
            return Mathf.Clamp01(0.5f + 0.5f * closing / range);
        }
    }

    [Serializable]
    [BotInput("target.is-current", "Is My Target", "Target",
        "1 if this ship is the one I'm already fighting, else 0. Good for not flip-flopping between targets.",
        Scope = InputScope.Ship)]
    public sealed class IsCurrentTargetInput : BotInput
    {
        public override float Evaluate(BotContext bot) =>
            bot.Target.IsShip && bot.Target.AgentId == bot.Blackboard.TargetAgentId ? 1f : 0f;
    }

    [Serializable]
    [BotInput("target.firing-solution", "Can Hit It", "Target",
        "1 if my main gun's shots could reach the target where it's going, else 0.", Scope = InputScope.Ship)]
    public sealed class FiringSolutionInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            if (!bot.Target.IsShip || bot.Shooting == null || !bot.Shooting.TryGetProjectileInfo(out IProjectileWeaponInfo weapon))
                return 0f;
            var inherited = weapon.InheritsOwnerVelocity ? bot.Self.Velocity : Vector2.zero;
            return AimSolver.TryIntercept(bot.Self.Position, inherited, weapon.ProjectileSpeed, bot.Target.Position,
                bot.Target.Velocity, weapon.ProjectileLifetime, out _, out _) ? 1f : 0f;
        }
    }

    [Serializable]
    [BotInput("target.enemies-near", "Enemies Nearby", "Target",
        "How many other enemies I know of within 'Radius' of the target: 0 = none, 1 = 'Crowd' or more.",
        Scope = InputScope.AnyTarget)]
    public sealed class EnemiesNearInput : BotInput
    {
        [Tooltip("How close counts as 'nearby'.")]
        public BotParam Radius = 12f;
        [Tooltip("How many enemies count as a crowd.")]
        public BotParam Crowd = 3f;

        public override float Evaluate(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return 0f;
            float radius = bot.Get(Radius);
            float radiusSquared = radius * radius;
            int count = 0;
            for (int i = 0; i < bot.Memory.Count; i++) {
                ref var record = ref bot.Memory[i];
                if (record.Relation != AgentRelation.Hostile || record.AgentId == bot.Target.AgentId || !record.IsKnown(bot.Time))
                    continue;
                if ((record.EstimatePosition(bot.Time) - bot.Target.Position).sqrMagnitude <= radiusSquared)
                    count++;
            }
            return InputMath.Ratio(count, bot.Get(Crowd));
        }
    }

    [Serializable]
    [BotInput("point.value", "Point Value", "Target",
        "The 'Value' set on the point of interest (clamped to 0..1). 0 for anything that isn't a point.",
        Scope = InputScope.Point)]
    public sealed class PointValueInput : BotInput
    {
        public override float Evaluate(BotContext bot) => bot.Target.IsPoint ? Mathf.Clamp01(bot.Target.Point.Value) : 0f;
    }
}
