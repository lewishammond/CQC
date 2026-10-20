namespace CQC.Game.AI.Utility
{
    /// <summary>
    /// Maps a normalised input (0..1) to a score (0..1). Optional on an input; mark implementations
    /// <c>[Serializable]</c> and <see cref="UtilityResponseCurveAttribute"/> to expose new shapes.
    /// </summary>
    public interface IResponseCurve
    {
        float Evaluate(float x);
    }
}
