namespace CQC.Game.Ship
{
    /// <summary>
    /// Supplies a ship's controls: <see cref="ShipInput"/> for players, an AI pilot for bots. Read from Update, possibly
    /// by more than one component per frame, so <see cref="Read"/> must not consume anything.
    /// </summary>
    public interface IShipControlSource
    {
        ShipControls Read();
    }

    internal static class ShipControlSources
    {
        /// <summary>False for null and for a destroyed component (Unity's fake-null).</summary>
        internal static bool IsAlive(IShipControlSource source) =>
            source is UnityEngine.Object unityObject ? unityObject != null : source != null;
    }
}
