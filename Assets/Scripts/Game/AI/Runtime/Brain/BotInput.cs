using System;

namespace CQC.Game.AI
{
    /// <summary>
    /// Something a bot can measure, as a number — usually normalised so 0..1 is the interesting range (distance as
    /// a fraction of a max range, health fraction…). Considerations feed it through a response curve.
    /// <para>
    /// To add one: derive from this class, add <see cref="BotInputAttribute"/>, and give it public fields
    /// (<see cref="BotParam"/> for numbers designers may wire, plain fields for fixed settings). It appears in the brain
    /// editor automatically. Inputs are shared between bots, so keep them stateless.
    /// </para>
    /// </summary>
    [Serializable]
    public abstract class BotInput
    {
        public abstract float Evaluate(BotContext bot);
    }

    /// <summary>
    /// Something a bot can do: fly somewhere, pick a target, shoot, press a button. The reasoner scores every action
    /// in a channel and runs the winner: <see cref="Enter"/> once, <see cref="Tick"/> every physics step while it
    /// stays chosen, <see cref="Exit"/> when another action wins.
    /// <para>
    /// To add one: derive from this class, add <see cref="BotActionAttribute"/>, and give it public fields like an
    /// input. Each bot gets its own copy (<see cref="CloneForAgent"/>), so per-bot state in fields is fine.
    /// Actions don't touch the ship directly; they write <see cref="BotContext.Intent"/>, which the pilot flies.
    /// </para>
    /// </summary>
    [Serializable]
    public abstract class BotAction
    {
        public virtual void Enter(BotContext bot) { }

        public abstract void Tick(BotContext bot);

        public virtual void Exit(BotContext bot) { }

        /// <summary>A copy for one bot. Override if the action holds references that must not be shared.</summary>
        public virtual BotAction CloneForAgent() => (BotAction)MemberwiseClone();
    }
}
