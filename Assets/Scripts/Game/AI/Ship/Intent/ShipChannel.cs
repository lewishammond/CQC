namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// The three independent things a pilot decides, usually one brain each. They tick in this order, so later channels
    /// can read earlier ones' intent (face where you are moving; fire only when facing).
    /// </summary>
    public enum ShipChannel
    {
        /// <summary>Where to fly.</summary>
        Move,
        /// <summary>Where the nose points.</summary>
        Facing,
        /// <summary>When to shoot.</summary>
        Trigger
    }
}
