namespace CQC.Game.Loading
{
    /// <summary>
    /// Told how many ships (players plus bots) the match has once its scene loads. Use this rather than
    /// <see cref="IRequiresPlayerCountSetup"/> for anything sized by ships in the arena, not by screens.
    /// </summary>
    public interface IRequiresCombatantCountSetup
    {
        void SetupForCombatants(int count);
    }
}
