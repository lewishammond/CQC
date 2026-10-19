using System;

namespace CQC.Game.AI.Actions
{
    [Serializable]
    [BotAction("targeting.select", "Pick Target", BotChannel.Targeting,
        "Makes the scored enemy ship my target. Scored once per enemy I know of; the best one wins.",
        Targets = TargetKind.Ship)]
    public sealed class SelectTargetAction : BotAction
    {
        public override void Enter(BotContext bot) => bot.Blackboard.SetTarget(bot.Target.AgentId, bot.Time);

        public override void Tick(BotContext bot)
        {
            if (bot.Target.IsShip)
                bot.Blackboard.SetTarget(bot.Target.AgentId, bot.Time);
        }
    }

    [Serializable]
    [BotAction("targeting.clear", "No Target", BotChannel.Targeting,
        "Stops fighting anyone. Wins when no 'Pick Target' scores higher (e.g. nobody is around).")]
    public sealed class ClearTargetAction : BotAction
    {
        public override void Tick(BotContext bot) => bot.Blackboard.SetTarget(0, bot.Time);
    }
}
