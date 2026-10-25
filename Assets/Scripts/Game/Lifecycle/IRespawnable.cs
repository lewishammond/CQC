namespace CQC.Game.Lifecycle
{
    /// <summary>
    /// A part of something that dies and comes back as the same object (a ship), with state to put right. The owner
    /// finds every implementation below it and calls these in turn, so each part resets itself.
    /// </summary>
    public interface IRespawnable
    {
        /// <summary>The owner just died. Stop anything that would look or act alive.</summary>
        void OnDied();

        /// <summary>The owner is back, already moved to its new spot. Return to a fresh, undamaged state.</summary>
        void OnRespawned();
    }
}
