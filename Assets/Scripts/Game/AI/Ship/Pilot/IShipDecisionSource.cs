using CQC.Game.AI.Utility.Runtime;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// Decides a channel instead of its brain. Put a component implementing this on the same GameObject as
    /// <see cref="AIShipPilot"/> (a tuning tool forcing one behaviour, a scripted sequence); whenever it returns true the
    /// pilot uses its decision, otherwise the channel's brain decides as usual.
    /// </summary>
    public interface IShipDecisionSource
    {
        /// <summary>True to decide <paramref name="channel"/> this step with <paramref name="decision"/>.</summary>
        bool TryGetDecision(ShipChannel channel, out BrainDecision decision);
    }
}
