using System;
using CQC.Game.Localization;

namespace CQC.Game.Playlists
{
    /// <summary>Inclusive range of player counts. Empty when <see cref="Min"/> is above <see cref="Max"/>.</summary>
    public readonly struct PlayerRange : IEquatable<PlayerRange>
    {
        public const int MaxSupportedPlayers = 4;

        /// <summary>Every player count the game supports.</summary>
        public static readonly PlayerRange Any = new(1, MaxSupportedPlayers);
        public static readonly PlayerRange Empty = new(1, 0);

        public PlayerRange(int min, int max)
        {
            Min = min;
            Max = max;
        }

        public int Min { get; }
        public int Max { get; }

        public bool IsEmpty => Min > Max;

        public bool Contains(int playerCount) => !IsEmpty && playerCount >= Min && playerCount <= Max;

        public bool Overlaps(PlayerRange other) => !Intersect(other).IsEmpty;

        public PlayerRange Intersect(PlayerRange other) => new(Math.Max(Min, other.Min), Math.Min(Max, other.Max));

        /// <summary>The smallest range covering both; an empty side is ignored.</summary>
        public PlayerRange Encapsulate(PlayerRange other)
        {
            if (IsEmpty)
                return other;
            if (other.IsEmpty)
                return this;
            return new PlayerRange(Math.Min(Min, other.Min), Math.Max(Max, other.Max));
        }

        public bool Equals(PlayerRange other) => IsEmpty ? other.IsEmpty : Min == other.Min && Max == other.Max;
        public override bool Equals(object obj) => obj is PlayerRange other && Equals(other);
        public override int GetHashCode() => IsEmpty ? 0 : HashCode.Combine(Min, Max);
        public static bool operator ==(PlayerRange a, PlayerRange b) => a.Equals(b);
        public static bool operator !=(PlayerRange a, PlayerRange b) => !a.Equals(b);

        /// <summary>"2", "1-4", or "-" when empty.</summary>
        public override string ToString() => IsEmpty ? "-" : Min == Max ? Min.ToString() : $"{Min}-{Max}";

        /// <summary>Player-facing text, e.g. "2-4" or "3". Formats come from the UI string table.</summary>
        public string ToDisplayString() => IsEmpty
            ? TextTables.Ui("Players.RangeEmpty")
            : Min == Max ? TextTables.Ui("Players.RangeExact", Min) : TextTables.Ui("Players.Range", Min, Max);
    }
}
