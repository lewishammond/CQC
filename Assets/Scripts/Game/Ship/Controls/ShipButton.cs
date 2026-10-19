using System;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// One of the 32 buttons a pilot (human or bot) can press on a ship. Mechanics listen to a button; control sources
    /// press it. Built-in ids live in <see cref="ShipButtons"/>; new mechanics declare their own
    /// <c>[ShipButtonId("Name")] public const int X = ShipButtons.FirstCustomIndex + n;</c> and it shows up in every
    /// ShipButton dropdown without touching ship code.
    /// </summary>
    [Serializable]
    public struct ShipButton : IEquatable<ShipButton>
    {
        public const int Count = 32;

        [SerializeField] private byte index;

        public ShipButton(int index)
        {
            if (index < 0 || index >= Count)
                throw new ArgumentOutOfRangeException(nameof(index), index, $"Ship buttons are 0..{Count - 1}.");
            this.index = (byte)index;
        }

        public int Index => index;
        public uint Mask => 1u << index;

        public bool Equals(ShipButton other) => index == other.index;
        public override bool Equals(object obj) => obj is ShipButton other && Equals(other);
        public override int GetHashCode() => index;
        public static bool operator ==(ShipButton a, ShipButton b) => a.index == b.index;
        public static bool operator !=(ShipButton a, ShipButton b) => a.index != b.index;
        public override string ToString() => $"ShipButton({index})";
    }

    /// <summary>Marks an <c>int</c> constant as a named <see cref="ShipButton"/> id for the Inspector dropdown.</summary>
    [AttributeUsage(AttributeTargets.Field)]
    public sealed class ShipButtonIdAttribute : Attribute
    {
        public ShipButtonIdAttribute(string displayName) => DisplayName = displayName;
        public string DisplayName { get; }
    }

    /// <summary>The ship's built-in buttons. Indices 16 and up are free for new or sample mechanics.</summary>
    public static class ShipButtons
    {
        [ShipButtonId("Primary Fire")] public const int PrimaryFireIndex = 0;
        [ShipButtonId("Flight Assist Toggle")] public const int FlightAssistToggleIndex = 1;
        [ShipButtonId("Secondary Fire")] public const int SecondaryFireIndex = 2;

        /// <summary>The first index that new mechanics may claim without clashing with built-in buttons.</summary>
        public const int FirstCustomIndex = 16;

        public static ShipButton PrimaryFire => new(PrimaryFireIndex);
        public static ShipButton FlightAssistToggle => new(FlightAssistToggleIndex);
        public static ShipButton SecondaryFire => new(SecondaryFireIndex);
    }
}
