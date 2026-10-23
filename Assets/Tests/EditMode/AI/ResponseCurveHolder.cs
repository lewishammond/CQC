using UnityEngine;
using CQC.Game.AI.Utility.Curves;

namespace CQC.Game.AI.Utility.Tests
{
    /// <summary>An asset with a curve field, as game code would declare one.</summary>
    public sealed class ResponseCurveHolder : ScriptableObject
    {
        [ResponseCurveAxis("Distance", "m")]
        public ResponseCurve Falloff = new(0f, 50f);
    }
}
