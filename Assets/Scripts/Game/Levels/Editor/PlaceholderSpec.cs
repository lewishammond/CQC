using System;
using UnityEngine;

namespace CQC.Game.Props
{
    public enum PlaceholderShape
    {
        /// <summary>A lumpy rock outline.</summary>
        Blob = 0,
        Circle = 1,
        Box = 2,
        Capsule = 3,
        Ring = 4,
    }

    /// <summary>Superficial35 colour ramps for placeholder art, dark to light.</summary>
    public enum PlaceholderColour
    {
        /// <summary>Warm brown rock.</summary>
        Rock = 0,
        /// <summary>Rusty orange metal.</summary>
        Rust = 1,
        /// <summary>Icy blue.</summary>
        Ice = 2,
        /// <summary>Mossy green.</summary>
        Moss = 3,
        /// <summary>Blue-grey hull plating.</summary>
        Steel = 4,
        /// <summary>Bright yellow-green signal paint.</summary>
        Signal = 5,
        /// <summary>Red cargo paint.</summary>
        Cargo = 6,
        /// <summary>Purple and pink.</summary>
        Royal = 7,
    }

    /// <summary>
    /// Describes a stand-in sprite for a prop that has no art yet. The editor bakes it into a pixel sprite in the
    /// palette's greys, so placeholders erode, shatter, light and collide like real art and can be swapped in place.
    /// </summary>
    [Serializable]
    public struct PlaceholderSpec
    {
        [Tooltip("Outline of the stand-in sprite.")]
        public PlaceholderShape shape;
        [Min(0.05f), Tooltip("Width in ships (1 = one ship).")]
        public float sizeInShips;
        [Range(0.2f, 3f), Tooltip("Height divided by width.")]
        public float aspect;
        [Tooltip("Changes the lumps of a Blob and the surface noise.")]
        public int seed;
        [Tooltip("Paints the top quarter in the key colour (magenta), which the shader replaces with a team colour.")]
        public bool keyColourTop;
        [Tooltip("Colour ramp of the stand-in art.")]
        public PlaceholderColour colour;

        public static PlaceholderSpec Default => new()
        {
            colour = PlaceholderColour.Rock,
            shape = PlaceholderShape.Blob,
            sizeInShips = 1f,
            aspect = 1f,
            seed = 1,
        };

        public int WidthPixels => PropUnits.ShipsToPixels(sizeInShips);
        public int HeightPixels => Mathf.Max(2, Mathf.RoundToInt(WidthPixels * aspect));
    }
}
