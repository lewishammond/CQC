namespace CQC.Game.Props
{
    /// <summary>Level tools measure sizes in ships, so "half a ship" means the same thing in art, data and editor.</summary>
    public static class PropUnits
    {
        /// <summary>Pixels per world unit for all prop art (matches the ships).</summary>
        public const float PixelsPerUnit = 100f;

        /// <summary>Width of one ship's sprite canvas in pixels (Aries).</summary>
        public const int ShipPixels = 128;

        /// <summary>Width of one ship in world units.</summary>
        public const float ShipSize = ShipPixels / PixelsPerUnit;

        public static float ShipsToUnits(float ships) => ships * ShipSize;
        public static float UnitsToShips(float units) => units / ShipSize;
        public static int ShipsToPixels(float ships) => UnityEngine.Mathf.Max(2, UnityEngine.Mathf.RoundToInt(ships * ShipPixels));
    }
}
