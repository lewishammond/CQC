using CQC.Game.Ship;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// What a pilot knows, read-only: for graph Values, debug tools and anything else that should see the world the way
    /// the AI does (late and imperfect), not the way it really is.
    /// </summary>
    public interface IShipPilotView
    {
        /// <summary>The AI ship's own state at the last tick.</summary>
        ShipSnapshot Self { get; }

        IShipKinematics Kinematics { get; }

        /// <summary>Null when the ship has no guns.</summary>
        IShipArmament Armament { get; }

        /// <summary>The channel's current target, or null.</summary>
        IPerceivedTarget GetTarget(ShipChannel channel);

        /// <summary>The behaviour running on <paramref name="channel"/>, or null.</summary>
        ShipBehaviour GetActiveBehaviour(ShipChannel channel);

        /// <summary>
        /// How the pilot sees <paramref name="target"/>: perceived (filtered) when it is one of the channels' targets,
        /// otherwise what its contact source knows (live, last seen, or nothing), or the true state when it has none.
        /// False when it is not trackable or not known.
        /// </summary>
        bool TryPerceive(UnityEngine.Object target, out ShipSnapshot snapshot);

        /// <summary>The last tick's intent.</summary>
        ShipIntent Intent { get; }

        /// <summary>The translator's clean output at the last tick.</summary>
        ShipControls Translated { get; }

        /// <summary>The final, humanised controls at the last tick.</summary>
        ShipControls Controls { get; }
    }
}
