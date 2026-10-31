using System;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Props.CTF
{
    /// <summary>
    /// Pulls the flag to a point behind the ship that carries it, with a Physics Core relative joint.
    /// The joint settings come from the few plain values below; the values on the constraint component are overwritten.
    /// The flag lets go by itself only when it stays stuck far from its spot (for example, trapped behind an asteroid).
    /// </summary>
    public partial class FlagAttachment : MonoBehaviour
    {
        // A critically damped spring is about 95% of the way to its target after this many radians of its natural frequency.
        private const float SettleRadians = 4.75f;

        // A force limit of zero means "no limit" on this joint, so the velocity motor gets a tiny limit to switch it off.
        private const float MotorOff = 1e-6f;

        // A far-away flag moving towards its spot slower than this, in metres per second, counts as blocked.
        private const float StuckSpeed = 1f;

        [SerializeField] private PhysicsConstraintRelative constraintRelative;
        [SerializeField] private PhysicsPose flagPose;

        [Tooltip("How far behind the ship the flag sits, in metres.")]
        [SerializeField, Min(0f)] private float followDistance = 2f;

        [Tooltip("About how long the flag takes to get to its spot behind a new carrier, in seconds. Smaller is snappier.")]
        [SerializeField, Min(0.05f)] private float snapTime = 0.7f;

        [Tooltip("How much the flag overshoots and wobbles around its spot. 0 = settles smoothly with no wobble, 1 = very springy.")]
        [SerializeField, Range(0f, 1f)] private float bounce = 0.4f;

        [Tooltip("About how long the flag takes to turn and face the same way as the ship, in seconds. Larger lets it swing and trail behind in turns.")]
        [SerializeField, Min(0.05f)] private float turnTime = 1.2f;

        [Tooltip("How far from its spot the flag must be to count as stuck, in metres.")]
        [SerializeField, Min(0.1f)] private float stuckDistance = 4f;

        [Tooltip("How long the flag must stay stuck before it lets go of the ship, in seconds.")]
        [SerializeField, Min(0f)] private float stuckTime = 0.75f;

        [Tooltip("How hard the flag brakes once nobody carries it. Higher stops it sooner; 20 stops it in about a tenth of a second.")]
        [SerializeField, Min(0f)] private float droppedFriction = 20f;

        private PhysicsPose carrier;
        private float graceTimeLeft;
        private float stuckTimer;

        /// <summary>The ship pose the flag follows, or null when nobody carries it.</summary>
        public PhysicsPose Carrier => carrier;

        /// <summary>Raised when the flag lets go because it stayed stuck. The argument is the ship that lost it.</summary>
        public event Action<PhysicsPose> BrokeLoose;

        /// <summary>Raised whenever the flag lets go of a ship, for any reason. The argument is the ship that let go.</summary>
        public event Action<PhysicsPose> Detached;

        private void Reset() {
            constraintRelative = GetComponent<PhysicsConstraintRelative>();
            flagPose = GetComponent<PhysicsPose>();
        }

        private void Awake() {
            if (carrier == null)
                constraintRelative.enabled = false;
        }

        // The flag's body is created when its pose enables, so it may not exist yet in Awake.
        private void Start() {
            if (carrier == null)
                SetFriction(droppedFriction);
        }

        private void OnEnable() {
            RegisterDebugMenu();
        }

        private void OnDisable() {
            UnregisterDebugMenu();
        }

        // Implemented in FlagAttachment.Debug.cs, which only compiles in debug builds.
        partial void RegisterDebugMenu();
        partial void UnregisterDebugMenu();

        /// <summary>
        /// Attaches the flag to a ship, or moves it to a new ship (for example, when another ship takes it).
        /// The flag travels to its spot over about <see cref="snapTime"/> seconds.
        /// </summary>
        public void AttachTo(PhysicsPose ship) {
            PhysicsBody flagBody = flagPose.body;
            if (flagBody.isValid && flagBody.type != PhysicsBody.BodyType.Dynamic)
                Debug.LogWarning($"{name}: the flag's Physics Pose must be Dynamic, or the joint can't move it. It is {flagBody.type}.", this);
            else if (flagBody.isValid && flagBody.mass <= 0f)
                Debug.LogWarning($"{name}: the flag's body has no mass, so the joint can't move it. Give it a Physics Shape with some density.", this);

            carrier = ship;
            graceTimeLeft = snapTime;
            stuckTimer = 0f;
            SetFriction(0f);

            constraintRelative.source = PhysicsConstraint.PoseSource.Custom;
            constraintRelative.poseA = ship;
            constraintRelative.poseB = flagPose;
            constraintRelative.callbackSource = PhysicsConstraint.CallbackSourceType.Off;
            constraintRelative.definition = BuildDefinition(constraintRelative.definition);

            if (constraintRelative.enabled)
                constraintRelative.Apply();
            else
                constraintRelative.enabled = true;

            // A new joint leaves sleeping bodies asleep, so a flag resting on the ground would ignore its carrier.
            if (constraintRelative.hasJoint)
                constraintRelative.joint.WakeBodies();
        }

        /// <summary>
        /// Lets go of <paramref name="ship"/> if it carries the flag. The flag then brakes hard to a stop (see <see cref="droppedFriction"/>).
        /// Does nothing when another ship (or nobody) carries the flag, so an old carrier can't drop a stolen flag.
        /// </summary>
        public void DetachFrom(PhysicsPose ship) {
            if (carrier == null || carrier != ship)
                return;

            carrier = null;
            constraintRelative.enabled = false;
            SetFriction(droppedFriction);
            Detached?.Invoke(ship);
        }

        // Top-down space has no ground, so the flag's "friction" is damping on its body.
        private void SetFriction(float damping) {
            PhysicsBody body = flagPose.body;
            if (!body.isValid)
                return;

            body.linearDamping = damping;
            body.angularDamping = damping;
        }

        private PhysicsRelativeJointDefinition BuildDefinition(PhysicsRelativeJointDefinition definition) {
            // Bounce lowers the damping below critical (1), so the flag overshoots its spot and wobbles back.
            float damping = Mathf.Lerp(1f, 0.15f, bounce);

            // The ship's forward is transform.up, so "behind" is down in the ship's local space.
            definition.autoAnchorA = false;
            definition.autoAnchorB = false;
            definition.localAnchorA = new PhysicsTransform(Vector2.down * followDistance);
            definition.localAnchorB = PhysicsTransform.identity;

            definition.linearVelocity = Vector2.zero;
            definition.angularVelocity = 0f;
            definition.maxForce = MotorOff;
            definition.maxTorque = MotorOff;

            definition.springLinearFrequency = SpringFrequency(snapTime);
            definition.springAngularFrequency = SpringFrequency(turnTime);
            definition.springLinearDamping = damping;
            definition.springAngularDamping = damping;
            // Despite the docs, a spring limit of zero means no spring force at all, so the limits must be set very high instead.
            definition.springMaxForce = float.MaxValue;
            definition.springMaxTorque = float.MaxValue;

            definition.collideConnected = false;
            definition.forceThreshold = float.MaxValue;
            definition.torqueThreshold = float.MaxValue;
            return definition;
        }

        // Lets the follow settings be tuned in the Inspector while a ship carries the flag.
        private void OnValidate() {
            if (!Application.isPlaying || carrier == null || constraintRelative == null || !constraintRelative.hasJoint)
                return;

            constraintRelative.definition = BuildDefinition(constraintRelative.definition);
            constraintRelative.ApplyDefinition();
        }

        private static float SpringFrequency(float settleTime) {
            return SettleRadians / (2f * Mathf.PI * settleTime);
        }

        private void FixedUpdate() {
            if (carrier == null)
                return;

            if (graceTimeLeft > 0f) {
                graceTimeLeft -= Time.fixedDeltaTime;
                return;
            }

            PhysicsBody carrierBody = carrier.body;
            PhysicsBody flagBody = flagPose.body;
            if (!carrierBody.isValid || !flagBody.isValid)
                return;

            stuckTimer = IsStuck(carrierBody, flagBody) ? stuckTimer + Time.fixedDeltaTime : 0f;

            if (stuckTimer < stuckTime)
                return;

            PhysicsPose lostBy = carrier;
            DetachFrom(lostBy);
            BrokeLoose?.Invoke(lostBy);
        }

        // Stuck means far from its spot AND barely moving towards it, as when something blocks it.
        // A flag that is only trailing behind in a fast turn or a bounce is still flying towards its spot, so it isn't stuck.
        private bool IsStuck(PhysicsBody carrierBody, PhysicsBody flagBody) {
            Vector2 spot = carrierBody.transform.TransformPoint(Vector2.down * followDistance);
            Vector2 toSpot = spot - flagBody.position;
            float distance = toSpot.magnitude;
            if (distance <= stuckDistance)
                return false;

            float speedTowardsSpot = Vector2.Dot(flagBody.linearVelocity, toSpot / distance);
            return speedTowardsSpot < StuckSpeed;
        }
    }
}
