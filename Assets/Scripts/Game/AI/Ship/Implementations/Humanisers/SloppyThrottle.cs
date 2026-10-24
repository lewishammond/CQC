using CQC.Game.AI.Utility.Curves;
using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Ship.Implementations
{
    /// <summary>
    /// How a less practised player really holds a stick: pushed to the rim or let go rather than finely feathered,
    /// leaning toward the eight main directions, and now and then not touching it for a moment (a lapse in attention).
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Humanisers/Sloppy Throttle", order = -817)]
    public sealed class SloppyThrottle : ShipHumaniser<SloppyThrottle.State>
    {
        /// <summary>The lapse in progress, if any.</summary>
        public sealed class State
        {
            public float LapseEndsAt = float.NegativeInfinity;
            public Vector2 HeldStick;
        }

        [Tooltip("At the sloppiest, sticks pushed further than this go to full; lighter ones are let go (0..1).")]
        [SerializeField, Range(0f, 1f)] private float fullPushAbove = 0.3f;

        [Tooltip("How many directions the stick leans toward (8 = up, down, left, right and diagonals).")]
        [SerializeField, Range(4, 16)] private int favouredDirections = 8;

        [Tooltip("At the sloppiest, how many lapses per second on average.")]
        [SerializeField, Range(0f, 2f)] private float maxLapsesPerSecond = 0.25f;

        [Tooltip("How long a lapse lasts, in seconds. The stick stays where it was.")]
        [SerializeField, Range(0f, 1f)] private float lapseSeconds = 0.3f;

        [Tooltip("How sloppy each skill is: 1 = all of the above, 0 = a precise stick and no lapses.")]
        [SerializeField, ResponseCurveAxis("Skill")] private ResponseCurve sloppinessBySkill = SkillCurve.Falling();

        protected override void Apply(in ShipPilotContext ctx, State state, in ShipControls translated,
            ref ShipControls controls)
        {
            if (ctx.Time < state.LapseEndsAt)
            {
                controls.Move = state.HeldStick;
                return;
            }

            float sloppiness = sloppinessBySkill.Evaluate(ctx.Skill);
            if (SkillCurve.IsOff(sloppiness))
                return;

            controls.Move = Coarsen(controls.Move, sloppiness);

            float lapseChanceThisStep = maxLapsesPerSecond * sloppiness * ctx.DeltaTime;
            if (ctx.Random.Chance(lapseChanceThisStep))
            {
                state.LapseEndsAt = ctx.Time + lapseSeconds;
                state.HeldStick = controls.Move;
            }
        }

        /// <summary>Blends the stick toward all-or-nothing push in one of the favoured directions.</summary>
        private Vector2 Coarsen(Vector2 stick, float sloppiness)
        {
            float push = stick.magnitude;
            if (push < Steering.ZeroLength)
                return stick;

            float coarsePush = push > fullPushAbove ? 1f : 0f;

            float step = 360f / favouredDirections;
            float angle = Vector2.SignedAngle(Vector2.up, stick);
            float snappedAngle = Mathf.Round(angle / step) * step;
            float coarseAngle = Mathf.LerpAngle(angle, snappedAngle, sloppiness);

            Vector2 direction = Steering.Rotate(Vector2.up, coarseAngle);
            return direction * Mathf.Lerp(push, coarsePush, sloppiness);
        }
    }
}
