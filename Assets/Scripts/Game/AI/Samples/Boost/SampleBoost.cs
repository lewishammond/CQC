// ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────
// Walkthrough: adding a new ship mechanic that players AND bots can use.
//
//   Step 1  Give it a button id (SampleBoostButtons).          → usable by name ("Sample Boost") everywhere a Button is asked for.
//   Step 2  Write the mechanic (SampleBoostMechanic).          → put it on the ship; it works for anyone pressing it.
//   Step 3  Bots can already use it: in a brain graph, add the built-in "Use Ability" action and type "Sample Boost" in its
//           Button field. Inputs "Ability Ready" / "Ability Recharge" read its IsReady / Cooldown01. No AI code.
//   Step 4  (Optional) Teach bots something new with your own action and input (SampleBoostAction, SampleDangerInput).
//           They show up in the graph's right-click menu under "Add Action" / "Add Input" after a recompile.
//
// Players: give the ship's PlayerShipControlSource a binding for "Sample Boost" (an input action), like Secondary Fire.
// See Assets/Scripts/Game/AI/Samples/README.md for the full tutorial.
// ─────────────────────────────────────────────────────────────────────────────────────────────────────────────────────

using System;
using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Samples
{
    /// <summary>Step 1: a button id. 16 and up are free for new mechanics.</summary>
    public static class SampleBoostButtons
    {
        [ShipButtonId("Sample Boost")] public const int BoostIndex = ShipButtons.FirstCustomIndex;

        public static ShipButton Boost => new(BoostIndex);
    }

    /// <summary>Step 2: a short forward burst of speed, then a cooldown.</summary>
    public sealed class SampleBoostMechanic : ShipMechanic
    {
        [Tooltip("Speed added in the direction the ship is pointing.")]
        [SerializeField, Min(0f)] private float boostSpeed = 18f;
        [Tooltip("Seconds before it can be used again.")]
        [SerializeField, Min(0f)] private float cooldown = 3f;

        private PhysicsPose pose;
        private float readyTime;

        // Works when added from code too (Reset only runs in the editor).
        public SampleBoostMechanic() => button = SampleBoostButtons.Boost;

        public override string DisplayName => "Boost";
        public override bool IsReady => base.IsReady && Time.time >= readyTime;
        public override float Cooldown01 => cooldown > 0f ? Mathf.Clamp01((readyTime - Time.time) / cooldown) : 0f;

        protected override void Awake()
        {
            base.Awake();
            pose = GetComponentInParent<PhysicsPose>();
        }

        protected override void OnPressed()
        {
            if (!IsReady || pose == null)
                return;
            var body = pose.body;
            if (!body.isValid)
                return;
            body.linearVelocity += (Vector2)pose.transform.up * boostSpeed;
            readyTime = Time.time + cooldown;
        }
    }

    /// <summary>
    /// Step 4a: a custom action. Presses Boost once each time the Abilities channel picks it. It's scored against the
    /// current target, so its considerations can ask about that target (e.g. "In Danger").
    /// </summary>
    [Serializable]
    [BotAction("sample.boost", "Boost (Sample)", BotChannel.Abilities,
        "Fires the sample Boost mechanic once when chosen. (Built-in 'Use Ability' with Button = Sample Boost does the same; " +
        "this shows how to write your own action.)", Targets = TargetKind.CurrentTarget)]
    public sealed class SampleBoostAction : BotAction
    {
        [Tooltip("Seconds to hold the button.")]
        public BotParam HoldTime = 0.1f;

        public override void Enter(BotContext bot) => bot.Intent.Hold(SampleBoostButtons.Boost, bot.Get(HoldTime));

        public override void Tick(BotContext bot) { }

        public override void Exit(BotContext bot) => bot.Intent.Release(SampleBoostButtons.Boost);
    }

    /// <summary>Step 4b: a custom input. How much danger the target puts me in: close AND pointing at me.</summary>
    [Serializable]
    [BotInput("sample.danger", "In Danger (Sample)", "Samples",
        "1 when the target is right on top of me and pointing at me, 0 when it's far away or looking elsewhere.",
        Scope = InputScope.Ship)]
    public sealed class SampleDangerInput : BotInput
    {
        [Tooltip("Distance at which the target stops being a threat.")]
        public BotParam Range = 15f;

        public override float Evaluate(BotContext bot)
        {
            if (!bot.World.TryGetAgent(bot.Target.AgentId, out var other))
                return 0f;
            var toMe = bot.Self.Position - other.Position;
            float near = 1f - Mathf.Clamp01(toMe.magnitude / Mathf.Max(0.01f, bot.Get(Range)));
            float aimed = toMe.sqrMagnitude > 0.0001f ? 1f - Vector2.Angle(other.Forward, toMe) / 180f : 1f;
            return near * aimed;
        }
    }
}
