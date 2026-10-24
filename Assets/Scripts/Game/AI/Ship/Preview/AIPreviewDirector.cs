using CQC.Game.AI.Utility.Difficulty;
using CQC.Game.AI.Utility.Runtime;
using CQC.Game.Loading;
using CQC.Game.Ship;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>
    /// Dev-only: runs the AI behaviour preview scene. Sits on the AI ship beside its <see cref="AIShipPilot"/> and lets
    /// you force any Move behaviour (or hand control back to the brain), change difficulty or skill, switch humanisers
    /// and perception filters on and off, slow or pause time, and reset the ships. The overlay (F1) drives all of it.
    /// Behaviour, humaniser and translator assets edited in the Inspector during Play Mode keep their changes.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed partial class AIPreviewDirector : MonoBehaviour, IShipDecisionSource
    {
        public enum Mode
        {
            /// <summary>The Move channel runs the behaviour picked in the overlay, against the target ship.</summary>
            Forced,
            /// <summary>The UtilityAgent's brains decide, as in a match.</summary>
            Brain
        }

        [Header("Ships")]
        [SerializeField] private AIShipPilot pilot;
        [SerializeField] private UtilityAgent agent;
        [SerializeField] private ShipPerception perception;
        [SerializeField] private ShipMovement aiShip;
        [SerializeField] private PreviewTargetDriver target;

        [Header("Choices shown in the overlay")]
        [Tooltip("Brains, translator and the starting humanisers/filters. Never modified; the preview flies a copy.")]
        [SerializeField] private ShipPilotProfile baseProfile;
        [SerializeField] private ShipBehaviour[] moveBehaviours = System.Array.Empty<ShipBehaviour>();
        [SerializeField] private ShipHumaniser[] humanisers = System.Array.Empty<ShipHumaniser>();
        [SerializeField] private ShipPerceptionFilter[] perceptionFilters = System.Array.Empty<ShipPerceptionFilter>();
        [SerializeField] private UtilityDifficulty[] difficulties = System.Array.Empty<UtilityDifficulty>();

        [Header("Start")]
        [SerializeField] private Mode mode = Mode.Forced;
        [SerializeField] private int forcedMoveIndex;
        [Tooltip("Off = the pilot always knows where its target is. On = it only knows what its sensors have seen " +
                 "(the view cone faces the nose, which doesn't turn until there is a Facing brain).")]
        [SerializeField] private bool useSensors;
        [SerializeField] private Vector2 aiSpawn = new(0f, -12f);
        [SerializeField] private Vector2 targetSpawn = new(0f, 12f);

        private bool[] m_HumaniserOn;
        private bool[] m_FilterOn;
        private float? m_SkillOverride;
        private ShipPilotProfile m_RuntimeProfile;
        private bool m_Ready;

        private float m_TimeScale = 1f;
        private bool m_Paused;
        private bool m_StepRequested;

        public Mode CurrentMode => mode;
        public ShipBehaviour ForcedMove => IsValidIndex(forcedMoveIndex, moveBehaviours) ? moveBehaviours[forcedMoveIndex] : null;
        public ShipPilot Pilot => pilot != null ? pilot.Pilot : null;
        public float EffectiveSkill => m_SkillOverride ?? UtilityDifficulty.SkillOf(agent != null ? agent.Difficulty : null);

        private void Awake()
        {
            m_HumaniserOn = new bool[humanisers.Length];
            for (int i = 0; i < humanisers.Length; i++)
                m_HumaniserOn[i] = true;

            m_FilterOn = new bool[perceptionFilters.Length];
            for (int i = 0; i < perceptionFilters.Length; i++)
                m_FilterOn[i] = true;
        }

        // Outside the game flow nobody runs the scene's loaders (object pools for weapons etc.), so the preview does.
        private async void Start()
        {
            foreach (MonoBehaviour behaviour in FindObjectsByType<MonoBehaviour>())
            {
                if (behaviour is IMustLoadBeforePlay loader && !loader.IsLoaded)
                    await loader.LoadBeforePlayAsync();
            }

            if (this == null)
                return;

            ResetShips();
            RebuildPilot();
            m_Ready = true;
        }

        private void OnDestroy()
        {
            Time.timeScale = 1f;
            if (m_RuntimeProfile != null)
                Destroy(m_RuntimeProfile);
            if (m_Backing != null)
                Destroy(m_Backing);
        }

        public bool TryGetDecision(ShipChannel channel, out BrainDecision decision)
        {
            decision = BrainDecision.None;

            // Facing and Trigger always come from their brains; the preview only overrides movement.
            if (mode != Mode.Forced || channel != ShipChannel.Move)
                return false;

            ShipBehaviour behaviour = ForcedMove;
            Object targetShip = target != null ? target.Ship : null;
            decision = new BrainDecision(0, -1, behaviour, targetShip, behaviour != null ? behaviour.name : "(none)",
                1f, -1, 0f, Time.time, Time.frameCount, false);
            return true;
        }

        private void Update()
        {
            ShipPilot running = Pilot;
            if (running != null)
            {
                running.SkillOverride = m_SkillOverride;
                running.IgnoreSensors = !useSensors;
            }

            HandleKeys();
        }

        private void FixedUpdate()
        {
            // A single step while paused: time ran for exactly this fixed update, so stop it again.
            if (m_StepRequested)
            {
                m_StepRequested = false;
                Time.timeScale = 0f;
            }
        }

        // ---- Controls the overlay calls ----

        public void SetMode(Mode newMode) => mode = newMode;

        public void SetForcedMove(int index)
        {
            if (IsValidIndex(index, moveBehaviours))
                forcedMoveIndex = index;
        }

        public void SetDifficulty(UtilityDifficulty difficulty)
        {
            if (agent != null)
                agent.Difficulty = difficulty;
        }

        /// <summary>Null = use the difficulty's skill.</summary>
        public void SetSkillOverride(float? skill) => m_SkillOverride = skill.HasValue ? Mathf.Clamp01(skill.Value) : null;

        public void SetHumaniser(int index, bool on)
        {
            if (!IsValidIndex(index, humanisers) || m_HumaniserOn[index] == on)
                return;
            m_HumaniserOn[index] = on;
            RebuildPilot();
        }

        public void SetAllHumanisers(bool on)
        {
            for (int i = 0; i < m_HumaniserOn.Length; i++)
                m_HumaniserOn[i] = on;
            RebuildPilot();
        }

        public void SetFilter(int index, bool on)
        {
            if (!IsValidIndex(index, perceptionFilters) || m_FilterOn[index] == on)
                return;
            m_FilterOn[index] = on;
            RebuildPilot();
        }

        /// <summary>Off = the pilot knows exactly where the target is; on = only what its sensors have seen.</summary>
        public void SetUseSensors(bool on) => useSensors = on;

        public bool UseSensors => useSensors;

        public void SetTimeScale(float scale)
        {
            m_TimeScale = scale;
            if (!m_Paused)
                Time.timeScale = scale;
        }

        public void SetPaused(bool paused)
        {
            m_Paused = paused;
            Time.timeScale = paused ? 0f : m_TimeScale;
        }

        public void StepOnce()
        {
            if (!m_Paused)
                return;
            m_StepRequested = true;
            Time.timeScale = 1f;
        }

        /// <summary>Puts both ships back at their spawns, at rest, and restarts the pilot with a new random seed.</summary>
        public void ResetAll()
        {
            ResetShips();
            RebuildPilot();
        }

        // ---- Internals ----

        /// <summary>
        /// Builds a fresh copy of the base profile with only the switched-on humanisers and filters, and gives it to the
        /// pilot. The pilot restarts its behaviours and picks a new seed.
        /// </summary>
        private void RebuildPilot()
        {
            if (pilot == null || baseProfile == null || m_HumaniserOn == null)
                return;

            ShipPilotProfile previous = m_RuntimeProfile;
            m_RuntimeProfile = ShipPilotProfile.Create(
                baseProfile.GetBinding(ShipChannel.Move),
                baseProfile.GetBinding(ShipChannel.Facing),
                baseProfile.GetBinding(ShipChannel.Trigger),
                baseProfile.Translator,
                Enabled(perceptionFilters, m_FilterOn),
                Enabled(humanisers, m_HumaniserOn));
            m_RuntimeProfile.name = baseProfile.name + " (preview)";

            pilot.SetProfile(m_RuntimeProfile);
            if (previous != null)
                Destroy(previous);
        }

        private static T[] Enabled<T>(T[] all, bool[] on)
        {
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (on[i])
                    count++;
            }

            var result = new T[count];
            int next = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (on[i])
                    result[next++] = all[i];
            }
            return result;
        }

        private void ResetShips()
        {
            PlaceShip(aiShip, aiSpawn, 0f);
            if (target != null)
            {
                PlaceShip(target.Ship, targetSpawn, 180f);
                target.Centre = targetSpawn;
                target.Pattern = target.Pattern;
            }
        }

        private static void PlaceShip(ShipMovement ship, Vector2 position, float headingDegrees)
        {
            if (ship == null)
                return;

            var pose = ship.GetComponent<PhysicsPose>();
            PhysicsBody body = pose != null ? pose.body : default;
            if (body.isValid)
            {
                body.transform = new PhysicsTransform(position, PhysicsRotate.FromDegrees(headingDegrees));
                body.linearVelocity = Vector2.zero;
                body.angularVelocity = 0f;
            }

            ship.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, 0f, headingDegrees));
            ship.ResetFlightState();
        }

        private static bool IsValidIndex<T>(int index, T[] array) => array != null && index >= 0 && index < array.Length;
    }
}
