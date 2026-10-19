using System;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Actions
{
    [Serializable]
    [BotAction("abilities.press", "Use Ability", BotChannel.Abilities,
        "Presses 'Button' (any ship ability: boost, missiles, shield...) for 'Hold Time' seconds, then waits 'Rest' " +
        "seconds before pressing again. Works with any ability without writing code.")]
    public sealed class PressButtonAction : BotAction
    {
        [Tooltip("The button to press.")]
        public ShipButton Button = ShipButtons.SecondaryFire;
        [Tooltip("Seconds to hold the button down.")]
        public BotParam HoldTime = 0.1f;
        [Tooltip("Seconds to wait after letting go before pressing again.")]
        public BotParam Rest = 1f;
        [Tooltip("Only press when the ship's ability says it's ready.")]
        public bool WaitUntilReady = true;

        [NonSerialized] private float nextPress;

        public override void Enter(BotContext bot) => nextPress = bot.Time;

        public override void Tick(BotContext bot)
        {
            if (bot.Time < nextPress)
                return;
            if (WaitUntilReady && bot.Mechanics != null && bot.Mechanics.TryGet(Button, out var mechanic) && !mechanic.IsReady)
                return;
            float hold = Mathf.Max(0f, bot.Get(HoldTime));
            bot.Intent.Hold(Button, hold);
            nextPress = bot.Time + hold + Mathf.Max(0.02f, bot.Get(Rest));
        }

        public override void Exit(BotContext bot) => bot.Intent.Release(Button);
    }

    [Serializable]
    [BotAction("abilities.idle", "Don't Use Abilities", BotChannel.Abilities, "Leaves every ability alone.")]
    public sealed class IdleAbilitiesAction : BotAction
    {
        public override void Tick(BotContext bot) { }
    }

    [Serializable]
    [BotAction("abilities.flight-assist", "Flight Assist", BotChannel.Abilities,
        "Turns flight assist on or off once when chosen (it stays that way afterwards).")]
    public sealed class FlightAssistAction : BotAction
    {
        public override void Enter(BotContext bot) => bot.Intent.Hold(ShipButtons.FlightAssistToggle, 0.05f);

        public override void Tick(BotContext bot) { }
    }
}
