using UnityEngine;
using CQC.Game.AI.Utility.Curves.Editor;
using CQC.Game.AI.Utility.Curves;
using CQC.Game.AI.Utility.Editor.Nodes;

namespace CQC.Game.AI.Utility.Editor.Curves
{
    /// <summary>Lets the curve editor edit a Value node's curve, looking the node up by id each time.</summary>
    public sealed class ValueNodeCurveHost : IResponseCurveHost
    {
        private readonly Hash128 m_NodeId;

        public ValueNodeCurveHost(Hash128 nodeId) => m_NodeId = nodeId;

        private ValueNode Node => ValueNodeRegistry.Find(m_NodeId);

        public bool IsAlive => Node != null;
        public IResponseCurve Curve => Node?.Curve;
        public string AxisLabel => Node?.AxisLabel;
        public string Unit => Node?.Unit;
        public float? Live => ResponseCurveLiveValues.Get(m_NodeId);

        public void SetCurve(IResponseCurve curve, string action)
        {
            ValueNode node = Node;
            if (node == null)
                return;
            node.SetCurve(curve);
            node.RefreshHeader();
            ValueNodeRegistry.NotifyCurveChanged(m_NodeId);
        }
    }
}
