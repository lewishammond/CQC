using CQC.Game.ShipDefinition;

namespace CQC.Game.Menu.PlayerJoin.ShipBrowse
{
    /// <summary>A wrapping position within a roster of <see cref="Count"/> ships.</summary>
    public readonly struct ShipRosterCursor
    {
        public ShipRosterCursor(int count, int index = 0)
        {
            Count = count;
            Index = ShipRoster.Wrap(index, count);
        }

        public int Count { get; }
        public int Index { get; }
        public int NextIndex => ShipRoster.Wrap(Index + 1, Count);
        public int PrevIndex => ShipRoster.Wrap(Index - 1, Count);

        public ShipRosterCursor Next() => new(Count, Index + 1);
        public ShipRosterCursor Prev() => new(Count, Index - 1);
    }
}
