#if UNITY_EDITOR
using CQC.Game.Utils;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.ShipSpawner
{
    public partial class ShipSpawner
    {
        private void OnDrawGizmosSelected()
        {
            Handles.color = Color.red;
            Handles.DrawWireDisc(transform.position, Vector3.forward, k_Radius);

            Gizmos.color = Color.red;
            GizmosExtensions.DrawArrow2D(
                transform.position,
                transform.position + transform.right * 0.3f, 0.05f);
        }
    }
}
#endif