namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// What an AI ship knows exists. Given one, the pilot sees a target only as a contact: live while visible, frozen at
    /// its last-seen state while remembered, and not at all once forgotten. <see cref="ShipPerception"/> is the usual one.
    /// </summary>
    public interface IShipContactSource
    {
        /// <summary>The contact for <paramref name="source"/>, if it is known.</summary>
        bool TryGet(UnityEngine.Object source, out ShipContact contact);
    }
}
