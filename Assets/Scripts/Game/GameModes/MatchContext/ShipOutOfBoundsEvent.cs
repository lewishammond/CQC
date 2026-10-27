namespace CQC.Game.GameModes
{
    /// <summary>
    /// A ship crossed the arena bounds. While <see cref="IsOutside"/>, it self-destructs at <see cref="Deadline"/> unless
    /// it flies back in first. Raised again with <see cref="IsOutside"/> false when it returns, dies or leaves play.
    /// </summary>
    public readonly struct ShipOutOfBoundsEvent
    {
        public readonly int ShipId;
        public readonly bool IsOutside;
        /// <summary>The <c>Time.time</c> the ship self-destructs; only meaningful while <see cref="IsOutside"/>.</summary>
        public readonly float Deadline;

        public ShipOutOfBoundsEvent(int shipId, bool isOutside, float deadline)
        {
            ShipId = shipId;
            IsOutside = isOutside;
            Deadline = deadline;
        }
    }
}
