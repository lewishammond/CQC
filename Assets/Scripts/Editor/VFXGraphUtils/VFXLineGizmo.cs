using UnityEngine;
using UnityEngine;
using UnityEngine.VFX;

namespace CQC.Editor.VFXGraphUtils
{
    [ExecuteAlways]
    [RequireComponent(typeof(VisualEffect))]
    public class VFXLineGizmo : MonoBehaviour
    {
        [SerializeField]
        private string lineProperty = "Line";

        [SerializeField]
        private Color color = Color.yellow;

        [SerializeField]
        private float endpointSize = 0.05f;

        private VisualEffect vfx;

        private void OnDrawGizmos()
        {
            if (vfx == null)
                vfx = GetComponent<VisualEffect>();

            if (vfx == null || vfx.visualEffectAsset == null)
                return;

            // VFX Graph compound Line property:
            // Line
            // ├── start
            // └── end
            string startName = lineProperty + "_start";
            string endName   = lineProperty + "_end";

            if (!vfx.HasVector3(startName) || !vfx.HasVector3(endName))
                return;

            Vector3 localStart = vfx.GetVector3(startName);
            Vector3 localEnd   = vfx.GetVector3(endName);

            // The Line is defined in VFX local space.
            Vector3 worldStart = transform.TransformPoint(localStart);
            Vector3 worldEnd   = transform.TransformPoint(localEnd);

            Gizmos.color = color;
            Gizmos.DrawLine(worldStart, worldEnd);

            Gizmos.DrawSphere(worldStart, endpointSize);
            Gizmos.DrawSphere(worldEnd, endpointSize);
        }
    }
}