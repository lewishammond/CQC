using System;
using CQC.Game.Props.CTF.Presentation;
using CQC.Game.Ship;
using CQC.Game.Teams;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props.CTF
{
    /// <summary>Where the flag is in its life.</summary>
    public enum FlagPhase
    {
        /// <summary>Sitting at its base as a trigger, waiting for a ship to pick it up. No timer runs.</summary>
        AtBase,
        /// <summary>Held by a ship and towed behind it. The flag is a solid collider.</summary>
        Carried,
        /// <summary>Loose in the arena as a trigger, with a timer running down to its return to base.</summary>
        Dropped,
    }

    /// <summary>What a ship does to the flag when it touches it.</summary>
    public enum FlagTouchOutcome
    {
        /// <summary>The touch does nothing.</summary>
        Ignore,
        /// <summary>The ship takes the flag and tows it.</summary>
        Take,
        /// <summary>The flag goes straight back to its base.</summary>
        ReturnToBase,
    }

    /// <summary>
    /// Runs the flag: at base, carried, dropped and the timer back to base. It drives <see cref="FlagTrigger"/>
    /// (trigger or solid), <see cref="FlagAttachment"/> (the tow joint) and <see cref="FlagView"/> (the look).
    /// </summary>
    public class FlagState : MonoBehaviour
    {
        [SerializeField, Tooltip("The team defending this flag: the other team takes it, this team returns it when it is " +
                                 "dropped. None = anyone can take it (free-for-all or single-flag modes).")]
        private TeamId defendingTeam = TeamId.None;
        [SerializeField] private FlagTrigger flagTrigger;
        [SerializeField] private FlagAttachment flagAttachment;
        [SerializeField] private FlagView flagView;
        [SerializeField] private PhysicsPose flagPose;

        [Tooltip("How long a dropped flag waits before it returns to its base, in seconds.")]
        [SerializeField, Min(0.1f)] private float returnTime = 10f;

        private FlagPhase m_Phase;
        private ShipMovement m_Carrier;
        private ShipLifecycle m_CarrierLifecycle;
        private float m_DropTimer;
        private bool m_Releasing;
        private Vector2 m_BasePosition;

        /// <summary>Where the flag is in its life.</summary>
        public FlagPhase Phase => m_Phase;

        /// <summary>The ship carrying the flag, or null when nobody does.</summary>
        public ShipMovement Carrier => m_Carrier;

        /// <summary>Raised after the phase changes.</summary>
        public event Action<FlagPhase> PhaseChanged;

        private void Reset() {
            flagTrigger = GetComponent<FlagTrigger>();
            flagAttachment = GetComponent<FlagAttachment>();
            flagView = GetComponent<FlagView>();
            flagPose = GetComponent<PhysicsPose>();
        }

        private void OnEnable() {
            flagTrigger.ShipEntered += OnShipEntered;
            flagTrigger.ShipContacted += OnShipContacted;
            flagAttachment.Detached += OnDetached;
        }

        private void OnDisable() {
            flagTrigger.ShipEntered -= OnShipEntered;
            flagTrigger.ShipContacted -= OnShipContacted;
            flagAttachment.Detached -= OnDetached;
            ForgetCarrier();
        }

        private void Start() {
            m_BasePosition = transform.position;
            ReturnToBase(instant: true);
        }

        private void Update() {
            switch (m_Phase) {
                case FlagPhase.Dropped:
                    m_DropTimer += Time.deltaTime;
                    if (m_DropTimer >= returnTime)
                        ReturnToBase(instant: false);
                    else
                        flagView.SetResetProgress(m_DropTimer / returnTime);
                    break;
                case FlagPhase.Carried when m_Carrier == null:
                    // The carrier was destroyed without dying (for example, it left the match).
                    Drop();
                    break;
            }
        }

        /// <summary>Puts the flag back at its base as a pickup trigger, with no timer.</summary>
        public void ReturnToBase(bool instant = false) {
            ReleaseCarrier();

            PhysicsBody body = flagPose.body;
            if (body.isValid) {
                body.transform = new PhysicsTransform(m_BasePosition);
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            flagTrigger.SetIsTrigger(true);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.AtBase, instant);
        }

        /// <summary>Lets go of the carrier. The flag becomes a trigger where it is and starts its timer back to base.</summary>
        public void Drop() {
            ReleaseCarrier();
            m_DropTimer = 0f;
            flagTrigger.SetIsTrigger(true);
            flagView.SetResetProgress(0f);
            SetPhase(FlagPhase.Dropped, instant: false);
        }

        /// <summary>Gives the flag to <paramref name="ship"/>, taking it from any previous carrier. The flag becomes a solid collider.</summary>
        public void Pickup(ShipMovement ship) {
            if (!ship.TryGetComponent(out PhysicsPose shipPose))
                return;

            ForgetCarrier();
            m_Carrier = ship;
            m_CarrierLifecycle = ship.GetComponentInParent<ShipLifecycle>();
            if (m_CarrierLifecycle != null)
                m_CarrierLifecycle.Died += OnCarrierDied;

            flagTrigger.SetIsTrigger(false);
            flagAttachment.AttachTo(shipPose);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.Carried, instant: false);
        }

        /// <summary>The team defending this flag; <see cref="TeamId.None"/> when anyone may take it.</summary>
        public TeamId DefendingTeam => defendingTeam;

        /// <summary>Whether <paramref name="ship"/> is on the side trying to capture this flag. Without teams, every
        /// ship is.</summary>
        public bool IsAttacker(ShipMovement ship)
        {
            var team = ShipTeam.Of(ship != null ? ship.gameObject : null);
            return defendingTeam == TeamId.None || team == TeamId.None || team != defendingTeam;
        }

        /// <summary>
        /// Works out what a ship's touch does: attackers take and tow it; defenders return it to base when it is lying
        /// loose and leave it alone at base.
        /// </summary>
        private FlagTouchOutcome ResolveTouch(ShipMovement ship, FlagPhase phase) {
            if (IsAttacker(ship))
                return FlagTouchOutcome.Take;
            return phase == FlagPhase.Dropped ? FlagTouchOutcome.ReturnToBase : FlagTouchOutcome.Ignore;
        }

        private void HandleTouch(ShipMovement ship) {
            if (ship == m_Carrier)
                return;

            switch (ResolveTouch(ship, m_Phase)) {
                case FlagTouchOutcome.Take:
                    Pickup(ship);
                    break;
                case FlagTouchOutcome.ReturnToBase:
                    ReturnToBase(instant: false);
                    break;
            }
        }

        // A ship overlapping the flag trigger: the flag is at its base or dropped.
        private void OnShipEntered(ShipMovement ship) {
            if (m_Phase != FlagPhase.Carried)
                HandleTouch(ship);
        }

        // A ship hitting the solid flag: the flag is carried, so another ship is trying to take it.
        private void OnShipContacted(ShipMovement ship) {
            if (m_Phase == FlagPhase.Carried)
                HandleTouch(ship);
        }

        private void OnCarrierDied(ShipLifecycle lifecycle, ShipDamage fatalHit) {
            Drop();
        }

        // The joint let go from outside this class (stuck flag, debug menu, other code), so the flag is dropped.
        private void OnDetached(PhysicsPose lostBy) {
            if (!m_Releasing && m_Phase == FlagPhase.Carried)
                Drop();
        }

        // Lets go of the joint and the carrier.
        private void ReleaseCarrier() {
            m_Releasing = true;
            flagAttachment.DetachFrom(flagAttachment.Carrier);
            m_Releasing = false;
            ForgetCarrier();
        }

        private void ForgetCarrier() {
            if (m_CarrierLifecycle != null)
                m_CarrierLifecycle.Died -= OnCarrierDied;
            m_CarrierLifecycle = null;
            m_Carrier = null;
        }

        private void SetPhase(FlagPhase phase, bool instant) {
            m_Phase = phase;
            flagView.SetState(VisualOf(phase), instant);
            PhaseChanged?.Invoke(phase);
        }

        private static FlagVisualState VisualOf(FlagPhase phase) => phase switch {
            FlagPhase.Carried => FlagVisualState.Carried,
            FlagPhase.Dropped => FlagVisualState.Dropped,
            _ => FlagVisualState.Docked,
        };
    }
}
