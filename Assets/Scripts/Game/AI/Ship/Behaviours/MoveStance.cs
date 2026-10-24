namespace CQC.Game.AI.Ship
{
    /// <summary>What a Move behaviour is for, so other brains (Facing, Trigger) can react to it without knowing each one.</summary>
    public enum MoveStance
    {
        /// <summary>Getting somewhere: wandering, searching, keeping off walls.</summary>
        Travel,
        /// <summary>Going after a target: chasing, strafing, holding range.</summary>
        Attack,
        /// <summary>Getting away from a target: fleeing, dodging.</summary>
        Evade
    }

    /// <summary>A Move behaviour's <see cref="MoveStance"/>. Every <see cref="ShipMoveBehaviour{TState}"/> has one.</summary>
    public interface IMoveStance
    {
        MoveStance Stance { get; }
    }
}
