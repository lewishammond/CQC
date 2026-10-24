using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Preview
{
    /// <summary>How the preview's target ship flies when nobody is flying it.</summary>
    public enum TargetPattern
    {
        Still,
        Circle,
        FigureEight,
        Strafe,
        RandomPoints,
        Evade
    }

    /// <summary>
    /// Dev-only: flies the AI preview's target ship along a simple pattern so behaviours have something to react to.
    /// Turn <see cref="PlayerControlled"/> on to fly it yourself with the ship's own input (keyboard or gamepad).
    /// </summary>
    public sealed class PreviewTargetDriver : MonoBehaviour, IShipControlSource
    {
        // Within this many metres of the point it's chasing, the stick eases off so it doesn't overshoot.
        private const float k_EaseDistance = 4f;

        [SerializeField] private ShipMovement ship;
        [SerializeField] private ShipController controller;
        [Tooltip("The AI ship, which Evade runs from.")]
        [SerializeField] private Transform chaser;

        [SerializeField] private TargetPattern pattern = TargetPattern.Circle;
        [Tooltip("How big the pattern is, in metres.")]
        [SerializeField, Min(1f)] private float patternSize = 15f;
        [Tooltip("Seconds for one lap of the pattern.")]
        [SerializeField, Min(1f)] private float lapSeconds = 20f;
        [Tooltip("How hard it pushes the stick (0..1).")]
        [SerializeField, Range(0f, 1f)] private float throttle = 0.6f;

        private bool m_PlayerControlled;
        private Vector2 m_Centre;
        private Vector2 m_RandomPoint;
        private float m_PatternTime;
        private ShipControls m_Controls;

        public TargetPattern Pattern
        {
            get => pattern;
            set
            {
                pattern = value;
                Restart();
            }
        }

        /// <summary>Starts the current pattern again from the beginning, around <see cref="Centre"/>.</summary>
        public void Restart()
        {
            m_PatternTime = 0f;
            m_RandomPoint = m_Centre;
        }

        public float PatternSize { get => patternSize; set => patternSize = Mathf.Max(1f, value); }
        public float LapSeconds { get => lapSeconds; set => lapSeconds = Mathf.Max(1f, value); }
        public float Throttle { get => throttle; set => throttle = Mathf.Clamp01(value); }

        /// <summary>True = the ship's own input flies it; false = this pattern does.</summary>
        public bool PlayerControlled
        {
            get => m_PlayerControlled;
            set
            {
                m_PlayerControlled = value;
                ApplyControlSource();
            }
        }

        public ShipMovement Ship => ship;

        /// <summary>The middle of every pattern; set when the scene starts and on reset.</summary>
        public Vector2 Centre { get => m_Centre; set => m_Centre = value; }

        private void Awake()
        {
            if (ship == null)
                ship = GetComponentInChildren<ShipMovement>();
            if (controller == null)
                controller = GetComponentInChildren<ShipController>();
            m_Centre = transform.position;
            m_RandomPoint = m_Centre;
        }

        private void OnEnable() => ApplyControlSource();

        private void OnDisable()
        {
            if (controller != null && ReferenceEquals(controller.ControlSource, this))
                controller.ControlSource = null;
        }

        private void ApplyControlSource()
        {
            if (controller == null || !isActiveAndEnabled)
                return;
            // Clearing the source hands the ship back to its own ShipInput.
            controller.ControlSource = m_PlayerControlled ? null : this;
        }

        public ShipControls Read() => m_Controls;

        private void FixedUpdate()
        {
            if (ship == null)
                return;

            m_PatternTime += Time.fixedDeltaTime;
            Vector2 position = ship.Position;

            if (pattern == TargetPattern.Still)
            {
                m_Controls = ShipControls.None;
                return;
            }

            Vector2 goal = GoalFor(position);
            Vector2 toGoal = goal - position;
            Vector2 move = Vector2.ClampMagnitude(toGoal / k_EaseDistance, 1f) * throttle;

            // Strafe keeps the nose pointing up so it slides sideways; everything else faces where it's going.
            Vector2 aim = pattern == TargetPattern.Strafe ? Vector2.up : move;

            m_Controls = new ShipControls { Move = move, Aim = aim };
        }

        private Vector2 GoalFor(Vector2 position)
        {
            // Aim a little ahead along the path so the ship keeps moving smoothly.
            float angle = (m_PatternTime + 0.5f) / lapSeconds * 2f * Mathf.PI;

            switch (pattern)
            {
                case TargetPattern.Circle:
                    return m_Centre + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * patternSize;

                case TargetPattern.FigureEight:
                    return m_Centre + new Vector2(Mathf.Sin(angle), Mathf.Sin(angle * 2f) * 0.5f) * patternSize;

                case TargetPattern.Strafe:
                    return m_Centre + new Vector2(Mathf.Sin(angle) * patternSize, 0f);

                case TargetPattern.RandomPoints:
                    if (Vector2.Distance(position, m_RandomPoint) < 3f)
                        m_RandomPoint = m_Centre + Random.insideUnitCircle * patternSize;
                    return m_RandomPoint;

                case TargetPattern.Evade:
                    return EvadeGoal(position);

                default:
                    return position;
            }
        }

        // Run directly away from the chaser, pulled back toward the centre the further out it gets.
        private Vector2 EvadeGoal(Vector2 position)
        {
            if (chaser == null)
                return m_Centre;

            Vector2 away = position - (Vector2)chaser.position;
            away = away.sqrMagnitude > 0.01f ? away.normalized : Vector2.up;
            Vector2 homePull = (m_Centre - position) / patternSize;
            return position + (away + homePull) * k_EaseDistance;
        }
    }
}
