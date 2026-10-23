namespace CQC.Game.AI.Utility.Runtime
{
    /// <summary>
    /// Notified after each brain evaluation, once every due brain has published. Read <see cref="UtilityBrain.Trace"/>
    /// and <see cref="UtilityBrainSet.GetUtilityTrace"/> synchronously; both are overwritten next evaluation.
    /// Used by the decision debugger (CQC_DEBUG_AI_DECISIONS).
    /// </summary>
    public interface IUtilityBrainObserver
    {
        void OnBrainEvaluated(UtilityBrain brain);
    }
}
