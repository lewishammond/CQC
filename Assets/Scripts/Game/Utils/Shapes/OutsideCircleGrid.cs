using UnityEngine;
using UnityEngine.UI;
using UnityEngine.UI.Extensions;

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
        private UIGridRenderer m_Grid;
        private Material m_RuntimeMaterial;
        private Material m_BaseMaterial;
        private Vector2 m_LastGridSize;

        private void OnEnable()
        {
            m_Graphic = GetComponent<Graphic>();
            m_Grid = GetComponent<UIGridRenderer>();
            cutout = transform.parent != null
                ? transform.parent.Find("Cutout")?.GetComponent<ShapesCircleCutout>()
                : null;
            UpdateSquareCells();
            m_Graphic.SetMaterialDirty();
        }

        private void LateUpdate()
        {
            UpdateSquareCells();
        }

        private void UpdateSquareCells()
        {
            if (m_Grid == null || transform is not RectTransform gridRect)
                return;

            Vector2 size = gridRect.rect.size;
            if (size == m_LastGridSize || size.y <= 0f)
                return;

            m_LastGridSize = size;
            m_Grid.GridColumns = Mathf.Max(1, Mathf.RoundToInt(m_Grid.GridRows * size.x / size.y));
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
