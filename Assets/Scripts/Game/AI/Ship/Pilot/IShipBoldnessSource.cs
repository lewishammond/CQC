namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// How much risk the pilot should take right now, 0 = normal care, 1 = all-in (e.g. late in a match and behind on
    /// score). Put one beside the <see cref="AIShipPilot"/>; the pipeline exposes it as
    /// <see cref="ShipPilotContext.Boldness"/>. Without one, boldness is 0.
    /// </summary>
    public interface IShipBoldnessSource
    {
        float Boldness { get; }
    }
}
