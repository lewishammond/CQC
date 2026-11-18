using System;
using Unity.Steamworks.Interop;

namespace CQC.Steam.Accounts
{
    /// <summary>A strongly typed Steam account identifier suitable for friends, invitations, and account lookups.</summary>
    [Serializable]
    public readonly struct SteamAccountId : IEquatable<SteamAccountId>
    {
        public SteamAccountId(ulong value)
        {
            Value = value;
        }

        /// <summary>The packed 64-bit Steam ID.</summary>
        public ulong Value { get; }

        public bool IsValid => Value != 0;

        public bool Equals(SteamAccountId other) => Value == other.Value;
        public override bool Equals(object obj) => obj is SteamAccountId other && Equals(other);
        public override int GetHashCode() => Value.GetHashCode();
        public override string ToString() => Value.ToString();
        public static bool operator ==(SteamAccountId left, SteamAccountId right) => left.Equals(right);
        public static bool operator !=(SteamAccountId left, SteamAccountId right) => !left.Equals(right);

        internal CSteamID ToNative() => new CSteamID(Value);
        internal static SteamAccountId FromNative(CSteamID value) => new SteamAccountId(value.ConvertToUint64());
    }
}
