using System;
using UnityEngine;

namespace CQC.Game.AI.Utility.Editor
{
    /// <summary>
    /// How a Value node stores its curve as a Graph Toolkit option: a holder around any <see cref="IResponseCurve"/>,
    /// so the kind of curve can change without changing the option's type.
    /// </summary>
    [Serializable]
    public sealed class ResponseCurveSlot
    {
        [SerializeReference] private IResponseCurve curve;

        public ResponseCurveSlot() { }

        public ResponseCurveSlot(IResponseCurve curve) => this.curve = curve;

        public IResponseCurve Curve
        {
            get => curve;
            set => curve = value;
        }
    }
}
