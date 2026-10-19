using System;
using UnityEngine;

namespace CQC.Game.AI.Actions
{
    [Serializable]
    [BotAction("weapons.fire", "Shoot", BotChannel.Weapons,
        "Aims at the target (leading it) and fires the main gun whenever lined up. How well depends on difficulty.",
        Targets = TargetKind.CurrentTarget)]
    public sealed class FirePrimaryAction : BotAction
    {
        [Tooltip("Aim where the target is going, not where it is.")]
        public bool Lead = true;

        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsShip)
                return;
            bot.Intent.Aim = new AimIntent { Mode = AimMode.Agent, AgentId = bot.Target.AgentId, Lead = Lead };
            bot.Intent.Fire = true;
        }
    }

    [Serializable]
    [BotAction("weapons.track", "Aim Without Shooting", BotChannel.Weapons,
        "Keeps the nose on the target but holds fire (e.g. while waiting for a clear shot).",
        Targets = TargetKind.CurrentTarget)]
    public sealed class TrackTargetAction : BotAction
    {
        [Tooltip("Aim where the target is going, not where it is.")]
        public bool Lead = true;

        public override void Tick(BotContext bot)
        {
            if (bot.Target.IsShip)
                bot.Intent.Aim = new AimIntent { Mode = AimMode.Agent, AgentId = bot.Target.AgentId, Lead = Lead };
        }
    }

    [Serializable]
    [BotAction("weapons.hold", "Hold Fire", BotChannel.Weapons,
        "Doesn't shoot; the ship points wherever the movement action wants.")]
    public sealed class HoldFireAction : BotAction
    {
        public override void Tick(BotContext bot) { }
    }

    [Serializable]
    [BotAction("weapons.shoot-point", "Shoot At Point", BotChannel.Weapons,
        "Fires at a point of interest (e.g. a destructible wall). Scored once per point.", Targets = TargetKind.Point)]
    public sealed class ShootPointAction : BotAction
    {
        public override void Tick(BotContext bot)
        {
            if (!bot.Target.IsValid)
                return;
            bot.Intent.Aim = new AimIntent { Mode = AimMode.Point, Point = bot.Target.Position };
            bot.Intent.Fire = true;
        }
    }

    [Serializable]
    [BotAction("weapons.face-velocity", "Face Travel Direction", BotChannel.Weapons,
        "Points the nose where the ship is going (fastest acceleration). Doesn't shoot.")]
    public sealed class FaceVelocityAction : BotAction
    {
        public override void Tick(BotContext bot)
        {
            var velocity = bot.Self.Velocity;
            if (velocity.sqrMagnitude > 1f)
                bot.Intent.Aim = new AimIntent { Mode = AimMode.Direction, Direction = velocity };
            else if (bot.Intent.Facing.Mode == AimMode.None)
                bot.Intent.Aim = new AimIntent { Mode = AimMode.Direction, Direction = bot.Self.Forward };
        }
    }
}
