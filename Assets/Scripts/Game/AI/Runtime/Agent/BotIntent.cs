using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI
{
    /// <summary>How a movement action wants to fly.</summary>
    public enum MoveMode
    {
        /// <summary>No preference: drift to a stop.</summary>
        None,
        /// <summary>Full speed towards <see cref="MoveIntent.Point"/>.</summary>
        Seek,
        /// <summary>Towards <see cref="MoveIntent.Point"/>, slowing to stop at <see cref="MoveIntent.Range"/> from it (backs off if closer).</summary>
        Arrive,
        /// <summary>Away from <see cref="MoveIntent.Point"/>.</summary>
        Flee,
        /// <summary>Circle <see cref="MoveIntent.Point"/> at <see cref="MoveIntent.Range"/>, direction from <see cref="MoveIntent.Clockwise"/>.</summary>
        Orbit,
        /// <summary>Fly with <see cref="MoveIntent.Velocity"/> directly.</summary>
        Velocity,
    }

    public struct MoveIntent
    {
        public MoveMode Mode;
        public Vector2 Point;
        public float Range;
        public bool Clockwise;
        public Vector2 Velocity;
        /// <summary>0..1 fraction of top speed.</summary>
        public float Throttle;
    }

    /// <summary>Where an action wants the nose.</summary>
    public enum AimMode
    {
        None,
        /// <summary>Along <see cref="AimIntent.Direction"/>.</summary>
        Direction,
        /// <summary>At <see cref="AimIntent.Point"/>.</summary>
        Point,
        /// <summary>At the ship <see cref="AimIntent.AgentId"/>, leading it if <see cref="AimIntent.Lead"/>.</summary>
        Agent,
    }

    public struct AimIntent
    {
        public AimMode Mode;
        public Vector2 Direction;
        public Vector2 Point;
        public int AgentId;
        public bool Lead;
    }

    /// <summary>
    /// What the running actions want this physics step. Actions write it in <see cref="BotAction.Tick"/>; the pilot
    /// turns it into stick and button input. Move, aim and fire are cleared every step, so an action that stops
    /// asking stops getting; button holds last for the time asked.
    /// </summary>
    public sealed class BotIntent
    {
        private readonly float[] buttonHoldUntil = new float[ShipButton.Count];
        private float now;

        public MoveIntent Move;
        /// <summary>Weapons-channel aim. Wins over <see cref="Facing"/>.</summary>
        public AimIntent Aim;
        /// <summary>Movement-channel preference for where to face when not aiming.</summary>
        public AimIntent Facing;
        /// <summary>Hold Primary Fire when lined up (the pilot still checks alignment, sight and range).</summary>
        public bool Fire;

        /// <summary>Holds <paramref name="button"/> for <paramref name="seconds"/> (at least one step).</summary>
        public void Hold(ShipButton button, float seconds)
        {
            buttonHoldUntil[button.Index] = Mathf.Max(buttonHoldUntil[button.Index], now + Mathf.Max(0.0001f, seconds));
        }

        public void Release(ShipButton button) => buttonHoldUntil[button.Index] = 0f;

        public bool IsHeld(ShipButton button) => buttonHoldUntil[button.Index] > now;

        /// <summary>Every button currently held, as <see cref="ShipControlFrame.Held"/> bits.</summary>
        public uint HeldButtons
        {
            get
            {
                uint held = 0;
                for (int i = 0; i < buttonHoldUntil.Length; i++) {
                    if (buttonHoldUntil[i] > now)
                        held |= 1u << i;
                }
                return held;
            }
        }

        internal void BeginStep(float time)
        {
            now = time;
            Move = default;
            Aim = default;
            Facing = default;
            Fire = false;
        }

        internal void ReleaseAll()
        {
            for (int i = 0; i < buttonHoldUntil.Length; i++)
                buttonHoldUntil[i] = 0f;
            Move = default;
            Aim = default;
            Facing = default;
            Fire = false;
        }
    }

    /// <summary>Notes the bot keeps for itself, shared by all its channels.</summary>
    public sealed class BotBlackboard
    {
        public const int SlotCount = 8;

        /// <summary>The ship the bot is fighting (an agent id), or 0 for none. Set by targeting actions.</summary>
        public int TargetAgentId;
        public float TargetChangedTime = float.NegativeInfinity;
        public float LastDamageTime = float.NegativeInfinity;
        /// <summary>Direction the last hit came from (pointing at the bot).</summary>
        public Vector2 LastDamageDirection;
        /// <summary>Spare numbers actions can use to talk to each other.</summary>
        public readonly float[] Slots = new float[SlotCount];

        public void SetTarget(int agentId, float time)
        {
            if (agentId == TargetAgentId)
                return;
            TargetAgentId = agentId;
            TargetChangedTime = time;
        }

        internal void Clear()
        {
            TargetAgentId = 0;
            TargetChangedTime = float.NegativeInfinity;
            LastDamageTime = float.NegativeInfinity;
            LastDamageDirection = default;
            System.Array.Clear(Slots, 0, Slots.Length);
        }
    }

    /// <summary>The thing an action is being scored against or acting on.</summary>
    public struct BotTarget
    {
        public TargetKind Kind;
        /// <summary>For ships: the agent id.</summary>
        public int AgentId;
        /// <summary>For points.</summary>
        public PointOfInterest Point;
        /// <summary>Where the bot believes the target is.</summary>
        public Vector2 Position;
        public Vector2 Velocity;
        public float Radius;

        public readonly bool IsShip => Kind == TargetKind.Ship && AgentId != 0;
        public readonly bool IsPoint => Kind == TargetKind.Point && Point != null;
        public readonly bool IsValid => IsShip || IsPoint;

        public readonly bool SameAs(in BotTarget other) =>
            Kind == other.Kind && AgentId == other.AgentId && Point == other.Point;

        public static BotTarget None => default;
    }
}
