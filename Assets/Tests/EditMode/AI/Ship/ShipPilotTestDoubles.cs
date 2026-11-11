using System.Collections.Generic;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Tests
{
    // Test doubles only: none of these is a real behaviour, and none has a CreateAssetMenu.

    /// <summary>A target the test moves by hand.</summary>
    public sealed class FakeTrackable : ScriptableObject, ITrackable
    {
        public bool Alive = true;
        public Vector2 At;
        public Vector2 Moving;
        public float Heading;

        public bool IsTrackable => Alive;
        public Vector2 Position => At;
        public Vector2 Velocity => Moving;
        public float HeadingDegrees => Heading;
        public float AngularVelocity => 0f;
    }

    public sealed class FakeKinematics : IShipKinematics
    {
        public float TopSpeed => 10f;
        public float AccelerationTime => 1f;
        public float StopTime => 1f;
        public float MaxTurnRate => 360f;
        public float TurnSettleTime => 0.25f;
        public float StrafeEfficiency => 0.65f;
        public float ReverseEfficiency => 0.5f;
        public bool FlightAssistOn => true;
        public bool CanAffordDash { get; set; }
        public float DashSpeed { get; set; } = 14f;
    }

    public sealed class CallLog
    {
        public readonly List<string> Calls = new();

        public void Add(string call) => Calls.Add(call);
    }

    public sealed class CountingState
    {
        public int Enters;
        public int Ticks;
        public int Exits;
    }

    /// <summary>Records lifecycle calls and moves to the perceived target.</summary>
    public sealed class RecordingMove : ShipMoveBehaviour<CountingState>
    {
        [System.NonSerialized] public CallLog Log;
        [System.NonSerialized] public CountingState LastState;
        [System.NonSerialized] public ShipPilotContext LastContext;

        protected override void Enter(in ShipPilotContext context, CountingState state)
        {
            state.Enters++;
            Log?.Add($"{name}.Enter");
        }

        protected override void Exit(in ShipPilotContext context, CountingState state)
        {
            state.Exits++;
            Log?.Add($"{name}.Exit");
        }

        protected override void Tick(in ShipPilotContext context, CountingState state, ref MoveIntent move)
        {
            state.Ticks++;
            LastState = state;
            LastContext = context;
            if (context.HasTarget)
                move.GoTo(context.Target.Perceived.Position);
            else
                move.Fly(Vector2.right * 100f);
        }
    }

    /// <summary>Flies in whatever direction the test sets, so humanisers get a known clean stick.</summary>
    public sealed class FlyDirection : ShipMoveBehaviour<NoState>
    {
        public Vector2 Direction = Vector2.right;

        protected override void Tick(in ShipPilotContext context, NoState state, ref MoveIntent move) =>
            move.Fly(Direction * 100f);
    }

    /// <summary>Faces wherever the move intent points, to prove Facing sees Move.</summary>
    public sealed class FaceMoveIntent : ShipFacingBehaviour<NoState>
    {
        [System.NonSerialized] public MoveIntent SeenMove;

        protected override void Tick(in ShipPilotContext context, NoState state, ref FacingIntent facing)
        {
            SeenMove = context.Intent.Move;
            facing.LookAt(context.Intent.Move.Point);
        }
    }

    /// <summary>Faces whatever direction the test sets.</summary>
    public sealed class FaceDirection : ShipFacingBehaviour<NoState>
    {
        public Vector2 Direction = Vector2.up;
        public float Tolerance;

        protected override void Tick(in ShipPilotContext context, NoState state, ref FacingIntent facing) =>
            facing.Face(Direction, Tolerance);
    }

    /// <summary>Guns with fixed facts the test sets.</summary>
    public sealed class FakeArmament : IShipArmament
    {
        public float Speed = 50f;
        public float Lifetime = 2f;
        public Vector2 Barrel = Vector2.up;
        public Vector2 Muzzle;

        public float PrimaryProjectileSpeed => Speed;
        public float PrimaryProjectileLifetime => Lifetime;
        public Vector2 PrimaryFireDirection => Barrel;
        public Vector2 PrimaryMuzzlePosition => Muzzle;

        public float Damage = 10f;
        public float AreaRadius;
        public float AreaDamage;
        public float Energy01 = 1f;
        public bool HasCharge = true;
        public float ShotInterval = 0.1f;
        public float SecondsUntilReady;

        public float PrimaryDamageAfter(float flightSeconds) => Damage;
        public float PrimaryAreaRadius => AreaRadius;
        public float PrimaryAreaDamage => AreaDamage;
        public float PrimaryEnergy01 => Energy01;
        public bool PrimaryHasEnergyForShot => HasCharge;
        public float PrimaryShotInterval => ShotInterval;
        public float PrimarySecondsUntilReady => SecondsUntilReady;
    }

    public sealed class AlwaysFire : ShipTriggerBehaviour<NoState>
    {
        protected override void Tick(in ShipPilotContext context, NoState state, ref TriggerIntent trigger) => trigger.Fire(5f);
    }

    /// <summary>Passes intent straight through: move toward the point or along the velocity, aim along facing.</summary>
    public sealed class DirectTranslator : ShipIntentTranslator<NoState>
    {
        protected override void Translate(in ShipPilotContext context, NoState state, ref ShipControls controls)
        {
            ShipIntent intent = context.Intent;
            controls.Move = intent.Move.Mode switch
            {
                MoveMode.ToPoint => intent.Move.Point - context.Self.Position,
                MoveMode.AtVelocity => intent.Move.Velocity,
                _ => Vector2.zero
            };
            controls.Aim = intent.Facing.DirectionFrom(context.Self.Position);
            controls.PrimaryFire = intent.Trigger.WantsFire;
        }
    }

    /// <summary>Adds a fixed offset to aim and logs what it received.</summary>
    public sealed class OffsetHumaniser : ShipHumaniser<NoState>
    {
        [System.NonSerialized] public CallLog Log;
        public Vector2 Offset;
        [System.NonSerialized] public ShipControls Received;
        [System.NonSerialized] public ShipControls Translated;

        protected override void Apply(in ShipPilotContext context, NoState state, in ShipControls translated, ref ShipControls controls)
        {
            Log?.Add(name);
            Received = controls;
            Translated = translated;
            controls.Aim += Offset;
        }
    }

    /// <summary>Shifts the perceived position; counts target changes.</summary>
    public sealed class ShiftPerception : ShipPerceptionFilter<CountingState>
    {
        public Vector2 Shift;
        [System.NonSerialized] public CountingState LastState;

        protected override void OnTargetChanged(in ShipPilotContext context, CountingState state)
        {
            state.Enters++;
            LastState = state;
        }

        protected override void Perceive(in ShipPilotContext context, CountingState state, in ShipSnapshot truth, ref ShipSnapshot perceived)
        {
            state.Ticks++;
            LastState = state;
            perceived.Position += Shift;
        }
    }

    /// <summary>A contact list the test fills by hand.</summary>
    public sealed class FakeContacts : IShipContactSource
    {
        public readonly List<ShipContact> Contacts = new();

        public void Add(FakeTrackable ship, bool visible, Vector2 lastSeenAt)
        {
            Contacts.Add(new ShipContact(ship, ship, default)
            {
                IsVisible = visible,
                LastSeen = new ShipSnapshot { Position = lastSeenAt, IsValid = true }
            });
        }

        public bool TryGet(Object source, out ShipContact contact)
        {
            for (int i = 0; i < Contacts.Count; i++)
            {
                if (Contacts[i].Source == source)
                {
                    contact = Contacts[i];
                    return true;
                }
            }

            contact = default;
            return false;
        }
    }
}
