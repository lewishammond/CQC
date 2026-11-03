using CQC.Game.Ship;

namespace CQC.Game.AI.Ship
{
    /// <summary>
    /// A trackable every pilot knows about without seeing it, like a flag or a base that players see on the HUD. The
    /// pilot reads its live state even when sensors are on, instead of treating it as unknown.
    /// </summary>
    public interface IPublicTrackable : ITrackable
    {
    }
}
