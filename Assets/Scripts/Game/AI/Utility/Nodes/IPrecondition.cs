using CQC.Game.AI.Utility.Runtime;


namespace CQC.Game.AI.Utility.Nodes
{
    /// <summary>
    /// A hard gate on a utility: when any precondition fails the utility scores 0 and its inputs are not evaluated.
    /// Mark implementations <c>[Serializable]</c> and <see cref="UtilityPreconditionAttribute"/> to expose them.
    /// </summary>
    public interface IPrecondition
    {
        bool IsMet(IUtilityBrain brain);
    }
}
