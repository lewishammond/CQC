using CQC.Game.Ship;
using CQC.Game.AI.Utility.Definitions;
using CQC.Game.AI.Utility.Runtime;
using UnityEngine;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Flies a ship from its <see cref="UtilityAgent"/>'s decisions. Each fixed step it reads the brains bound in the
    /// profile, runs the <see cref="ShipPilot"/> pipeline, and while enabled replaces the ship's player input as the
    /// control source of its <see cref="ShipController"/> and <see cref="ShipShooting"/>. Add it to the ship's
    /// <see cref="ShipActivation"/> controls so it stops with them.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UtilityAgent))]
    public sealed class AIShipPilot : MonoBehaviour, IShipControlSource
    {
        [SerializeField] private ShipPilotProfile profile;
        [Tooltip("Seeds this pilot's random stream. 0 = a different seed each run.")]
        [SerializeField] private uint seed;

        [Header("Ship (found on this object, its children or parents when empty)")]
        [SerializeField] private ShipMovement movement;
        [SerializeField] private ShipController controller;
        [SerializeField] private ShipShooting shooting;

        private UtilityAgent m_Agent;
        private IShipDecisionSource m_DecisionSource;
        private ShipPilot m_Pilot;
        private ShipControls m_Controls;

        /// <summary>The running pipeline, or null with no profile. Read it for debugging and Values.</summary>
        public ShipPilot Pilot => m_Pilot;

        public ShipPilotProfile Profile => profile;

        private void Awake() => Build();

        // Also called from Build: a bot installer can call SetProfile on an inactive ship, before Awake has run.
        private void FindShipParts()
        {
            if (m_Agent == null)
                m_Agent = GetComponent<UtilityAgent>();
            if (movement == null)
                movement = FindOnShip<ShipMovement>();
            if (controller == null)
                controller = FindOnShip<ShipController>();
            if (shooting == null)
                shooting = FindOnShip<ShipShooting>();
        }

        private T FindOnShip<T>() where T : Component
        {
            T found = GetComponentInChildren<T>();
            return found != null ? found : GetComponentInParent<T>();
        }

        /// <summary>Swaps the profile at runtime (bot spawner, difficulty change). Running behaviours exit first.</summary>
        public void SetProfile(ShipPilotProfile newProfile)
        {
            m_Pilot?.Stop();
            profile = newProfile;
            Build();
        }

        private void Build()
        {
            m_Pilot = null;
            m_Controls = ShipControls.None;
            FindShipParts();

            // Optional: something on this object that decides channels instead of the brains (tuning tools). Looked up
            // on every build, so one added after this component is picked up by the next SetProfile.
            TryGetComponent(out m_DecisionSource);

            if (profile == null)
                return;

            if (movement == null)
            {
                Debug.LogError($"{nameof(AIShipPilot)} on {name} needs a {nameof(ShipMovement)} on this object, a child or a parent.", this);
                return;
            }

            if (profile.Translators == null || profile.Translators.Length == 0)
                Debug.LogWarning($"{nameof(AIShipPilot)} on {name}: {profile.name} has no translators, so the ship won't move.", this);

            uint pilotSeed = seed != 0 ? seed : (uint)Random.Range(1, int.MaxValue);
            // Strip Unity's fake-null so the pipeline's Armament is a real null for unarmed ships.
            IShipArmament armament = shooting != null ? shooting : null;
            // Optional: with a ShipPerception beside the agent, the pilot only knows what its sensors have seen.
            TryGetComponent(out IShipContactSource contacts);
            // Optional: something that says how much risk to take (late-match desperation).
            TryGetComponent(out IShipBoldnessSource boldness);
            m_Pilot = new ShipPilot(profile, gameObject, movement, movement, armament, pilotSeed, contacts, boldness);
        }

        private void OnEnable()
        {
            if (controller != null)
                controller.ControlSource = this;
            if (shooting != null)
                shooting.ControlSource = this;
        }

        private void OnDisable()
        {
            if (controller != null && ReferenceEquals(controller.ControlSource, this))
                controller.ControlSource = null;
            if (shooting != null && ReferenceEquals(shooting.ControlSource, this))
                shooting.ControlSource = null;

            m_Pilot?.Stop();
            m_Controls = ShipControls.None;
        }

        private void FixedUpdate()
        {
            if (m_Pilot == null)
                return;

            Feed(ShipChannel.Move);
            Feed(ShipChannel.Facing);
            Feed(ShipChannel.Trigger);

            m_Controls = m_Pilot.Tick(Time.time, Time.fixedDeltaTime, m_Agent.Difficulty);
            if (m_Controls.Dash)
            {
                m_DashFrame = Time.frameCount;
                m_DashSide = m_Controls.DashSide;
            }
        }

        // A dash decided in a physics step is a press on this frame only, so later reads don't dash again.
        private int m_DashFrame = -1;
        private int m_DashSide;

        public ShipControls Read()
        {
            ShipControls controls = m_Controls;
            controls.Dash = m_DashFrame == Time.frameCount;
            controls.DashSide = controls.Dash ? m_DashSide : 0;
            return controls;
        }

        private void Feed(ShipChannel channel)
        {
            if (m_DecisionSource != null && m_DecisionSource.TryGetDecision(channel, out BrainDecision forced))
            {
                m_Pilot.SetDecision(channel, forced);
                return;
            }

            UtilityBrainId id = profile.GetBinding(channel).brain;
            IUtilityBrain brain = id != null ? m_Agent.GetBrain(id) : null;
            m_Pilot.SetDecision(channel, brain != null ? brain.Current : BrainDecision.None);
        }
    }
}
