using System;

namespace CQC.Steam.RemotePlayTogether
{
    /// <summary>
    /// A participant connected through Steam Remote Play Together.
    /// </summary>
    public readonly struct RemotePlayTogetherSession : IEquatable<RemotePlayTogetherSession>
    {
        public RemotePlayTogetherSession(
            uint id,
            ulong steamId,
            uint guestId,
            string clientName,
            RemotePlayDeviceFormFactor deviceFormFactor,
            int width,
            int height)
        {
            Id = id;
            SteamId = steamId;
            GuestId = guestId;
            ClientName = clientName ?? string.Empty;
            DeviceFormFactor = deviceFormFactor;
            Width = width;
            Height = height;
        }

        /// <summary>Steam's transient identifier for this Remote Play connection.</summary>
        public uint Id { get; }

        /// <summary>The participant's Steam ID, or zero for an anonymous guest.</summary>
        public ulong SteamId { get; }

        /// <summary>Steam's guest identifier, or zero when this is not a guest connection.</summary>
        public uint GuestId { get; }

        /// <summary>The name reported by the participant's Steam client.</summary>
        public string ClientName { get; }

        public RemotePlayDeviceFormFactor DeviceFormFactor { get; }
        public int Width { get; }
        public int Height { get; }

        public bool IsGuest => GuestId != 0;

        public bool Equals(RemotePlayTogetherSession other) => Id == other.Id;
        public override bool Equals(object obj) => obj is RemotePlayTogetherSession other && Equals(other);
        public override int GetHashCode() => (int)Id;
        public static bool operator ==(RemotePlayTogetherSession left, RemotePlayTogetherSession right) => left.Equals(right);
        public static bool operator !=(RemotePlayTogetherSession left, RemotePlayTogetherSession right) => !left.Equals(right);
    }

    /// <summary>The coarse device category reported by Steam for a Remote Play participant.</summary>
    public enum RemotePlayDeviceFormFactor
    {
        Unknown,
        Phone,
        Tablet,
        Computer,
        Television,
        VrHeadset
    }
}
