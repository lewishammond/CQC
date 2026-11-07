namespace CQC.Game.Props.Hill.Presentation
{
    /// <summary>Which look a hill shows. Gameplay decides the state and passes it to <see cref="HillZoneView.SetState"/>.</summary>
    public enum HillVisualState
    {
        /// <summary>Not the current hill: nothing drawn.</summary>
        Hidden,
        /// <summary>Picked as the next hill but still locked; shows the activation progress.</summary>
        Pending,
        /// <summary>Live and empty: mode colour.</summary>
        Neutral,
        /// <summary>One scorer alone inside and scoring: holder colour.</summary>
        Held,
        /// <summary>Rivals inside together: warning look, nobody scores.</summary>
        Contested,
    }
}
