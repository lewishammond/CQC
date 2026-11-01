namespace CQC.Game.Props.CTF.Presentation
{
    /// <summary>Which look the flag shows. Gameplay code decides the state and passes it to <see cref="FlagView.SetState"/>.</summary>
    public enum FlagVisualState
    {
        /// <summary>Sitting on its stand at the team base.</summary>
        Docked,
        /// <summary>Loose in the arena, waiting to be picked up or returned.</summary>
        Dropped,
        /// <summary>Following a ship that holds it.</summary>
        Carried,
        /// <summary>Just brought into the scoring base: plays the capture animation, then goes hidden.</summary>
        Captured,
        /// <summary>Hidden at its home base while the respawn countdown runs (after a capture or before the first spawn).</summary>
        Respawning,
    }
}
