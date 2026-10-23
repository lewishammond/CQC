using CQC.Game.AI.Utility.Runtime;


namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// Supplies one raw input value for a utility (distance in metres, speed in m/s, ammo count…). Return raw units:
    /// the Input block normalises, curves and clamps it. Mark implementations <c>[Serializable]</c> and
    /// <see cref="UtilityValueProviderAttribute"/> so the graph can offer them; serialized fields become node settings.
    /// </summary>
    public interface IUtilityValueProvider
    {
        float GetValue(IUtilityBrain brain);
    }
}
