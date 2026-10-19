using System;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Inputs
{
    internal static class InputMath
    {
        /// <summary><paramref name="value"/> as a 0..1 share of <paramref name="range"/>.</summary>
        public static float Ratio(float value, float range) =>
            range > 0f ? Mathf.Clamp01(value / range) : value > 0f ? 1f : 0f;
    }

    [Serializable]
    [BotInput("self.health", "My Health", "Me", "How healthy my ship is: 1 = full health, 0 = about to explode.")]
    public sealed class MyHealthInput : BotInput
    {
        public override float Evaluate(BotContext bot) => bot.Self.Health01;
    }

    [Serializable]
    [BotInput("self.since-damaged", "Time Since I Was Hit", "Me",
        "How long ago I last took damage: 0 = just now, 1 = 'Window' seconds or more ago (or never).")]
    public sealed class TimeSinceDamagedInput : BotInput
    {
        [Tooltip("Seconds that count as 'a long time ago'.")]
        public BotParam Window = 5f;

        public override float Evaluate(BotContext bot) =>
            InputMath.Ratio(bot.Time - bot.Blackboard.LastDamageTime, bot.Get(Window));
    }

    [Serializable]
    [BotInput("self.speed", "My Speed", "Me", "How fast I'm flying: 0 = still, 1 = my ship's top speed.")]
    public sealed class MySpeedInput : BotInput
    {
        public override float Evaluate(BotContext bot)
        {
            float top = bot.Movement != null ? bot.Movement.TopSpeed : 0f;
            return top > 0f ? Mathf.Clamp01(bot.Self.Velocity.magnitude / top) : 0f;
        }
    }

    [Serializable]
    [BotInput("self.time-in-action", "Time Doing This", "Me",
        "How long I've been doing the action being scored: 0 = not doing it / just started, 1 = 'Window' seconds or more.")]
    public sealed class TimeInActionInput : BotInput
    {
        [Tooltip("Seconds that count as 'a long time'.")]
        public BotParam Window = 5f;

        public override float Evaluate(BotContext bot) =>
            bot.IsCurrentOption ? InputMath.Ratio(bot.TimeInAction, bot.Get(Window)) : 0f;
    }

    [Serializable]
    [BotInput("self.is-current", "Already Doing This", "Me",
        "1 if the action being scored is the one I'm already doing (with the same target), else 0.")]
    public sealed class IsCurrentOptionInput : BotInput
    {
        public override float Evaluate(BotContext bot) => bot.IsCurrentOption ? 1f : 0f;
    }

    [Serializable]
    [BotInput("self.nearest-wall", "Nearest Wall", "Me",
        "How close the nearest wall is: 0 = touching, 1 = 'Range' or further away.")]
    public sealed class NearestWallInput : BotInput
    {
        [Tooltip("Distance that counts as 'far from walls'.")]
        public BotParam Range = 6f;

        public override float Evaluate(BotContext bot) =>
            InputMath.Ratio(bot.Sensor.NearestDistance, bot.Get(Range));
    }

    [Serializable]
    [BotInput("self.random", "Random", "Me",
        "A random number from 0 to 1, re-rolled every 'Every' seconds. Makes bots less predictable.")]
    public sealed class RandomInput : BotInput
    {
        [Tooltip("Seconds between new random numbers.")]
        public BotParam Every = 2f;

        // Inputs are shared by every bot using the brain, so the roll is a hash of bot, target and time slot, not state.
        public override float Evaluate(BotContext bot)
        {
            uint slot = (uint)Mathf.FloorToInt(bot.Time / Mathf.Max(0.05f, bot.Get(Every)));
            uint hash = (uint)bot.Self.Id * 0x9E3779B1u ^ (uint)bot.Target.AgentId * 0x85EBCA77u ^ slot * 0xC2B2AE3Du;
            hash ^= hash >> 15;
            hash *= 0x2C1B3C6Du;
            hash ^= hash >> 12;
            return (hash & 0xFFFFFF) / (float)0x1000000;
        }
    }

    [Serializable]
    [BotInput("self.mechanic-ready", "Ability Ready", "Abilities",
        "1 if the ship has the ability on 'Button' and it can be used right now, else 0.")]
    public sealed class MechanicReadyInput : BotInput
    {
        [Tooltip("The button the ability is on.")]
        public ShipButton Button = ShipButtons.SecondaryFire;

        public override float Evaluate(BotContext bot) =>
            bot.Mechanics != null && bot.Mechanics.TryGet(Button, out var mechanic) && mechanic.IsReady ? 1f : 0f;
    }

    [Serializable]
    [BotInput("self.mechanic-cooldown", "Ability Recharge", "Abilities",
        "How recharged the ability on 'Button' is: 0 = just used, 1 = ready. 0 if the ship doesn't have it.")]
    public sealed class MechanicCooldownInput : BotInput
    {
        [Tooltip("The button the ability is on.")]
        public ShipButton Button = ShipButtons.SecondaryFire;

        public override float Evaluate(BotContext bot) =>
            bot.Mechanics != null && bot.Mechanics.TryGet(Button, out var mechanic) ? 1f - Mathf.Clamp01(mechanic.Cooldown01) : 0f;
    }
}
