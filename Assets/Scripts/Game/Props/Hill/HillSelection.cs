namespace CQC.Game.Props.Hill
{
    /// <summary>How King of the Hill picks which hill is live.</summary>
    public enum HillSelection
    {
        /// <summary>The hill with the lowest marker index, for the whole match.</summary>
        Fixed,
        /// <summary>A random hill, which moves to another random hill (never the same one twice in a row) once it has
        /// been held for long enough.</summary>
        Random,
    }
}
