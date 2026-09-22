using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Menu.PlayerJoin
{
    [ExecuteAlways]
    [RequireComponent(typeof(Graphic))]
    public sealed class OutsideCircleGrid : MonoBehaviour, IMaterialModifier
    {
        private static readonly int CutoutCenterId = Shader.PropertyToID("_CutoutCenter");
        private static readonly int CutoutRadiusId = Shader.PropertyToID("_CutoutRadius");

        [SerializeField] private ShapesCircleCutout cutout;

        private Graphic m_Graphic;
        private Material m_RuntimeMaterial;
        private Material m_BaseMaterial;

        private void OnEnable()
        {
            m_Graphic = GetComponent<Graphic>();
            cutout = transform.parent != null
                ? transform.parent.Find("Cutout")?.GetComponent<ShapesCircleCutout>()
                : null;
            m_Graphic.SetMaterialDirty();
        }

        private void OnDisable()
        {
            if (m_RuntimeMaterial != null)
                DestroyImmediate(m_RuntimeMaterial);
            m_RuntimeMaterial = null;
            m_BaseMaterial = null;
        }

        public Material GetModifiedMaterial(Material baseMaterial)
        {
            if (cutout == null && transform.parent != null)
                cutout = transform.parent.Find("Cutout")?.GetComponent<ShapesCircleCutout>();

            RectTransform gridRect = transform as RectTransform;
            if (cutout == null || gridRect == null ||
                !cutout.TryGetLocalCircle(gridRect, out Vector2 center, out float radius))
                return baseMaterial;

            if (m_RuntimeMaterial == null || m_BaseMaterial != baseMaterial)
            {
                if (m_RuntimeMaterial != null)
                    DestroyImmediate(m_RuntimeMaterial);

                Shader shader = Shader.Find("CQC/UI/OutsideCircleGrid");
                if (shader == null)
                    return baseMaterial;

                m_RuntimeMaterial = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave
                };
                m_BaseMaterial = baseMaterial;
            }

            m_RuntimeMaterial.SetVector(CutoutCenterId, center);
            m_RuntimeMaterial.SetFloat(CutoutRadiusId, radius);
            return m_RuntimeMaterial;
        }
    }
}
