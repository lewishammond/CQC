using CQC.Game.Props.Hill;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Fights an intruder for the current hill from inside the ring: flies at the Move target (a hostile, from the
    /// Hostiles In Hill target) but never past <see cref="insideShare"/> of the hill's radius, so chasing someone off
    /// doesn't drag us off the hill too. Turns back toward the centre when momentum would carry us out. With no hill it
    /// chases the target like Chase Target.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/AI/Ship/Move/KOTH/Clear Hill", order = -816)]
    public sealed class ClearHill : ShipTargetMoveBehaviour<NoState>
    {
        [Tooltip("Furthest from the centre we fly while fighting, as a share of the hill's radius.")]
        [SerializeField, Range(0.1f, 1f)] private float insideShare = 0.7f;

        [Tooltip("Seconds of drift to look ahead: if we'd be past Inside Share by then, turn back toward the centre.")]
        [SerializeField, Min(0f)] private float driftLookSeconds = 0.6f;

        [Tooltip("Stop this many metres short of a target that is inside the ring.")]
        [SerializeField, Min(0f)] private float followDistance = 4f;

        [Tooltip("0 = drift after it lazily, 1 = as fast as possible.")]
        [SerializeField, Range(0f, 1f)] private float urgency = 1f;

        protected override void Tick(in ShipPilotContext ctx, NoState state, in ShipSnapshot target, ref MoveIntent move)
        {
            HillZone hill = HillIntel.Current;
            if (hill == null)
            {
                move.GoTo(target.Position, urgency, followDistance);
                return;
            }

            Vector2 centre = hill.Position;
            Vector2 spot = HillGeometry.KeepInside(centre, hill.Radius, ctx.Self.Position, ctx.Self.Velocity, driftLookSeconds,
                insideShare, target.Position);
            // Close in on someone inside the ring; hold the edge spot exactly when they are outside it.
            float arrive = spot == target.Position ? followDistance : 0.5f;
            move.GoTo(spot, urgency, arrive);
        }
    }
}
