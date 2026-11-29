using System;
using CQC.Game.GameModes;
using CQC.Game.Levels;
using CQC.Game.Props.CTF.Presentation;
using CQC.Game.Ship;
using CQC.Game.Teams;
using CQC.Game.UI.Palette;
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
        /// <summary>
        /// Captured (or not spawned yet): hidden at its home base with no collider, so nothing can touch it. Its
        /// <see cref="FlagBase"/> runs the countdown and calls <see cref="FlagState.Respawn"/> when it ends.
        /// </summary>
        Respawning,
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
    /// Runs the flag: at base, carried, dropped, the timer back to base, and captured/respawning. It drives
    /// <see cref="FlagTrigger"/> (trigger, solid or off), <see cref="FlagAttachment"/> (the tow joint) and
    /// <see cref="FlagView"/> (the look). A <see cref="FlagBase"/> spawns it and decides when it is captured and when it
    /// respawns; a flag placed by hand without a base just starts at base where it stands.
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

        [Tooltip("The carrier's top speed is multiplied by this while it tows the flag, so hunters can catch it. 1 = no slow.")]
        [SerializeField, Range(0.3f, 1f)] private float carrierTopSpeedMultiplier = 0.85f;

        private FlagPhase m_Phase;
        private ShipMovement m_Carrier;
        private ShipLifecycle m_CarrierLifecycle;
        private ShipStatModifiers m_CarrierStats;
        private float m_DropTimer;
        private bool m_Releasing;
        private Vector2 m_BasePosition;
        private bool m_Initialised;
        private bool m_StartHidden;
        private bool m_CapturePlaying;
        private bool m_RespawnPending;

        /// <summary>Where the flag is in its life.</summary>
        public FlagPhase Phase => m_Phase;

        /// <summary>True while the flag sits at its base. Only then can its team score with the enemy flag.</summary>
        public bool IsHome => m_Phase == FlagPhase.AtBase;

        /// <summary>The ship carrying the flag, or null when nobody does.</summary>
        public ShipMovement Carrier => m_Carrier;

        /// <summary>Where the flag sits when it is home, in world space.</summary>
        public Vector2 BasePosition => m_BasePosition;

        /// <summary>Seconds until a dropped flag returns to its base on its own; 0 unless <see cref="FlagPhase.Dropped"/>.</summary>
        public float ReturnSecondsLeft => m_Phase == FlagPhase.Dropped ? Mathf.Max(0f, returnTime - m_DropTimer) : 0f;

        /// <summary>Raised after the phase changes.</summary>
        public event Action<FlagPhase> PhaseChanged;

        /// <summary>Raised when the flag is captured, with the ship that carried it in, before the capture animation plays.</summary>
        public event Action<FlagState, ShipMovement> Captured;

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
            flagView.CaptureFinished += OnCaptureFinished;
        }

        private void OnDisable() {
            flagTrigger.ShipEntered -= OnShipEntered;
            flagTrigger.ShipContacted -= OnShipContacted;
            flagAttachment.Detached -= OnDetached;
            flagView.CaptureFinished -= OnCaptureFinished;
            ForgetCarrier();
        }

        /// <summary>
        /// Sets the flag up for its <see cref="FlagBase"/>: where home is, which team defends it (and its colour).
        /// <paramref name="startHidden"/> starts it in <see cref="FlagPhase.Respawning"/>, waiting for the base's first
        /// spawn countdown. Call straight after instantiating, before <c>Start</c>.
        /// </summary>
        public void Initialise(Vector2 basePosition, TeamId team, bool startHidden) {
            m_Initialised = true;
            m_BasePosition = basePosition;
            m_StartHidden = startHidden;
            defendingTeam = team;
            if (team != TeamId.None)
                flagView.SetTeamColour(SwatchOf(team));
            // Hide straight away, so the base can call Respawn even before this flag's Start.
            if (startHidden)
                Hide(instant: true);
        }

        private void Start() {
            if (m_StartHidden)
                return;

            // A flag placed by hand with no base is home where it stands.
            if (!m_Initialised)
                m_BasePosition = transform.position;
            ReturnToBase(instant: true);
        }

        private void Update() {
            switch (m_Phase) {
                case FlagPhase.Dropped:
                    m_DropTimer += Time.deltaTime;
                    // Nobody should have to leave the arena to fetch it: a flag lying (or drifting) outside goes home.
                    if (m_DropTimer >= returnTime || IsOutsideArena()) {
                        ReturnToBase(instant: false);
                        RaiseStatus(FlagStatus.Returned, -1);
                    }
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
            MoveBodyHome();
            flagTrigger.SetCollidable(true);
            flagTrigger.SetIsTrigger(true);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.AtBase, instant);
        }

        /// <summary>Lets go of the carrier. The flag becomes a trigger where it is and starts its timer back to base.</summary>
        public void Drop() {
            if (m_Phase == FlagPhase.Respawning)
                return;

            int dropper = m_Phase == FlagPhase.Carried && m_Carrier != null ? ShipOwner.IdOf(m_Carrier.gameObject) : -1;
            bool wasCarried = m_Phase == FlagPhase.Carried;
            ReleaseCarrier();
            m_DropTimer = 0f;
            flagTrigger.SetIsTrigger(true);
            flagView.SetResetProgress(0f);
            SetPhase(FlagPhase.Dropped, instant: false);
            if (wasCarried)
                RaiseStatus(FlagStatus.Dropped, dropper);
            if (IsOutsideArena()) {
                ReturnToBase(instant: false);
                RaiseStatus(FlagStatus.Returned, -1);
            }
        }

        private bool IsOutsideArena() {
            var level = LevelRoot.Current;
            var arena = level != null ? level.Arena : null;
            return arena != null && !arena.Contains(transform.position);
        }

        /// <summary>Gives the flag to <paramref name="ship"/>, taking it from any previous carrier. The flag becomes a solid collider.</summary>
        public void Pickup(ShipMovement ship) {
            if (m_Phase == FlagPhase.Respawning || !ship.TryGetComponent(out PhysicsPose shipPose))
                return;

            ForgetCarrier();
            m_Carrier = ship;
            m_CarrierLifecycle = ship.GetComponentInParent<ShipLifecycle>();
            if (m_CarrierLifecycle != null)
                m_CarrierLifecycle.Died += OnCarrierDied;
            m_CarrierStats = ship.GetComponentInParent<ShipStatModifiers>();
            if (m_CarrierStats != null && carrierTopSpeedMultiplier < 1f)
                m_CarrierStats.Add(this, ShipStat.TopSpeed, 0f, carrierTopSpeedMultiplier);

            flagTrigger.SetIsTrigger(false);
            flagAttachment.AttachTo(shipPose);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.Carried, instant: false);
            RaiseStatus(FlagStatus.Taken, ShipOwner.IdOf(ship.gameObject));
        }

        private void RaiseStatus(FlagStatus status, int shipId) {
            if (MatchContext.HasInstance)
                MatchContext.Instance.RaiseFlagStatusChanged(new FlagStatusEvent(status, shipId, defendingTeam));
        }

        /// <summary>
        /// Scores the flag: lets go of <paramref name="by"/>, turns the collider off, raises <see cref="Captured"/> and
        /// plays the capture animation into <paramref name="scoringBaseCentre"/>. The flag then waits hidden at home in
        /// <see cref="FlagPhase.Respawning"/> until its base calls <see cref="Respawn"/>.
        /// </summary>
        public void Capture(ShipMovement by, Vector2 scoringBaseCentre) {
            if (m_Phase == FlagPhase.Respawning)
                return;

            ReleaseCarrier();
            StopBody();
            flagTrigger.SetCollidable(false);
            flagView.HideResetTimer();
            m_CapturePlaying = true;
            m_RespawnPending = false;
            SetPhase(FlagPhase.Respawning, instant: false, updateView: false);
            Captured?.Invoke(this, by);

            TeamId scorer = ShipTeam.Of(by != null ? by.gameObject : null);
            flagView.PlayCapture(scoringBaseCentre, SwatchOf(scorer != TeamId.None ? scorer : TeamOpposing(defendingTeam)));
        }

        /// <summary>
        /// Hides the flag at home with no collider, in <see cref="FlagPhase.Respawning"/>. Its base calls this before the
        /// first spawn.
        /// </summary>
        public void Hide(bool instant) {
            ReleaseCarrier();
            MoveBodyHome();
            flagTrigger.SetCollidable(false);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.Respawning, instant);
        }

        /// <summary>
        /// Ends <see cref="FlagPhase.Respawning"/>: the flag powers on at its base. If the capture animation is still
        /// playing, it respawns as soon as that finishes.
        /// </summary>
        public void Respawn() {
            if (m_Phase != FlagPhase.Respawning)
                return;
            if (m_CapturePlaying) {
                m_RespawnPending = true;
                return;
            }

            MoveBodyHome();
            flagTrigger.SetCollidable(true);
            flagTrigger.SetIsTrigger(true);
            flagView.HideResetTimer();
            SetPhase(FlagPhase.AtBase, instant: false, updateView: false);
            flagView.PlayRespawn();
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

        /// <summary>The flag and base colour of <paramref name="team"/>, matching <c>Team.ColourOf</c>.</summary>
        public static Superficial35Swatch SwatchOf(TeamId team) =>
            team == TeamId.B ? Superficial35Swatch.Red : Superficial35Swatch.Blue;

        private static TeamId TeamOpposing(TeamId team) => team == TeamId.A ? TeamId.B : TeamId.A;

        /// <summary>
        /// Works out what a ship's touch does: attackers take and tow it; defenders return it to base when it is lying
        /// loose and leave it alone at base. Nobody can touch it while it respawns.
        /// </summary>
        private FlagTouchOutcome ResolveTouch(ShipMovement ship, FlagPhase phase) {
            if (phase == FlagPhase.Respawning)
                return FlagTouchOutcome.Ignore;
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
                    RaiseStatus(FlagStatus.Returned, ShipOwner.IdOf(ship.gameObject));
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

        // The capture animation is over and the flag is hidden: it goes home to wait out the respawn countdown.
        private void OnCaptureFinished() {
            if (!m_CapturePlaying)
                return;

            m_CapturePlaying = false;
            MoveBodyHome();
            flagView.SetState(FlagVisualState.Respawning, instant: true);
            if (m_RespawnPending) {
                m_RespawnPending = false;
                Respawn();
            }
        }

        private void MoveBodyHome() {
            PhysicsBody body = flagPose.body;
            if (body.isValid)
                body.transform = new PhysicsTransform(m_BasePosition);
            StopBody();
        }

        private void StopBody() {
            PhysicsBody body = flagPose.body;
            if (!body.isValid)
                return;
            body.linearVelocity = Vector2.zero;
            body.angularVelocity = 0f;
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
            if (m_CarrierStats != null)
                m_CarrierStats.RemoveAll(this);
            m_CarrierStats = null;
            m_Carrier = null;
        }

        private void SetPhase(FlagPhase phase, bool instant, bool updateView = true) {
            m_Phase = phase;
            if (updateView)
                flagView.SetState(VisualOf(phase), instant);
            PhaseChanged?.Invoke(phase);
        }

        private static FlagVisualState VisualOf(FlagPhase phase) => phase switch {
            FlagPhase.Carried => FlagVisualState.Carried,
            FlagPhase.Dropped => FlagVisualState.Dropped,
            FlagPhase.Respawning => FlagVisualState.Respawning,
            _ => FlagVisualState.Docked,
        };
    }
}
