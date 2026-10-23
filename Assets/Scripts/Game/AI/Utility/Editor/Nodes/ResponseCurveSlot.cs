using System;
using UnityEngine;
using CQC.Game.AI.Utility.Curves;

namespace CQC.Game.AI.Utility.Editor.Nodes
{
    /// <summary>
    /// How a Value node stores its curve as a Graph Toolkit option: a holder around any <see cref="IResponseCurve"/>,
    /// so the kind of curve can change without changing the option's type. It also carries what the curve editor
    /// shows about the node (axis label, unit, node id for live values); the node keeps those up to date.
    /// </summary>
    [Serializable]
    public sealed class ResponseCurveSlot
    {
        [SerializeReference] private IResponseCurve curve;
        [SerializeField, HideInInspector] private string axisLabel;
        [SerializeField, HideInInspector] private string unit;
        [SerializeField, HideInInspector] private Hash128 nodeId;

        public ResponseCurveSlot() { }

        public ResponseCurveSlot(IResponseCurve curve) => this.curve = curve;

        public IResponseCurve Curve
        {
            get => curve;
            set => curve = value;
        }

        /// <summary>The X axis title, e.g. "Speed (m/s)".</summary>
        public string AxisLabel => axisLabel;

        /// <summary>Unit of the raw value, e.g. "m/s"; may be empty.</summary>
        public string Unit => unit;

        /// <summary>The Value node this curve belongs to.</summary>
        public Hash128 NodeId => nodeId;

        /// <summary>Copies the node's details in; false when they were already current.</summary>
        public bool SetNodeInfo(string newAxisLabel, string newUnit, Hash128 newNodeId)
        {
            if (axisLabel == newAxisLabel && unit == newUnit && nodeId == newNodeId)
                return false;
            axisLabel = newAxisLabel;
            unit = newUnit;
            nodeId = newNodeId;
            return true;
        }
    }
}
