using UnityEngine;

namespace CQC.Game.UI {
    /// <summary>Drives a filled UI Image for stamina, health, and other resource bars.</summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(UnityEngine.UI.Image))]
    [AddComponentMenu("CQC/UI/Fill Image")]
    public sealed class FillImage : MonoBehaviour, UnityEngine.UI.IMeshModifier {
        public enum FillDirection { LeftToRight, RightToLeft, BottomToTop, TopToBottom }

        [SerializeField, Range(0f, 1f)] private float fillAmount = 1f;
        [SerializeField] private FillDirection direction;
        [Tooltip("Pitch of the dot-matrix cells in canvas units. Zero draws a continuous bar.")]
        [SerializeField, Min(0f)] private float cellSize;
        [Tooltip("Fraction of each cell left empty between dots.")]
        [SerializeField, Range(0f, 0.9f)] private float cellGap = 0.2f;

        private UnityEngine.UI.Image m_Image;

        public float FillAmount {
            get => fillAmount;
            set {
                fillAmount = float.IsNaN(value) ? 0f : Mathf.Clamp01(value);
                ApplyFill(); 
            }
        }

        public FillDirection Direction {
            get => direction;
            set {
                direction = value;
                ApplyFill();
            }
        }

        /// <summary>Sets normalized progress; suitable for a UnityEvent float callback.</summary>
        public void SetFillAmount(float value) {
            FillAmount = value;
        }

        /// <summary>Sets progress from a resource value. A nonpositive maximum shows empty.</summary>
        public void SetValue(float current, float maximum) {
            FillAmount = maximum > 0f ? current / maximum : 0f;
        }

        private void Reset() {
            m_Image = GetComponent<UnityEngine.UI.Image>();
            m_Image.raycastTarget = false;
            ApplyFill();
        }

        private void OnEnable() {
            ApplyFill();
        }

        private void OnDisable() {
            if (m_Image != null)
                m_Image.SetVerticesDirty();
        }

        // Unity renders an unfilled quad when Image has no sprite, even in Filled mode.
        // Trim that quad here so solid-color bars work without a source sprite.
        public void ModifyMesh(UnityEngine.UI.VertexHelper vertices) {
            if (!isActiveAndEnabled || m_Image == null || m_Image.overrideSprite != null)
                return;

            if (fillAmount <= 0f) {
                vertices.Clear();
                return;
            }

            Rect rect = m_Image.GetPixelAdjustedRect();
            bool horizontal = direction == FillDirection.LeftToRight || direction == FillDirection.RightToLeft;
            bool reverse = direction == FillDirection.RightToLeft || direction == FillDirection.TopToBottom;
            if (cellSize > 0f && vertices.currentVertCount > 0) {
                BuildCells(vertices, rect, horizontal, reverse);
                return;
            }

            float origin = horizontal ? (reverse ? rect.xMax : rect.xMin) : (reverse ? rect.yMax : rect.yMin);
            var vertex = new UIVertex();
            for (int index = 0; index < vertices.currentVertCount; index++) {
                vertices.PopulateUIVertex(ref vertex, index);
                if (horizontal)
                    vertex.position.x = Mathf.Lerp(origin, vertex.position.x, fillAmount);
                else
                    vertex.position.y = Mathf.Lerp(origin, vertex.position.y, fillAmount);
                vertices.SetUIVertex(vertex, index);
            }
        }

        // Replaces the quad with a grid of square dots; fill lights whole columns along the fill axis.
        private void BuildCells(UnityEngine.UI.VertexHelper vertices, Rect rect, bool horizontal, bool reverse) {
            var vertex = new UIVertex();
            vertices.PopulateUIVertex(ref vertex, 0);
            vertices.Clear();

            float dot = cellSize * (1f - cellGap);
            float inset = (cellSize - dot) * 0.5f;
            int columns = Mathf.FloorToInt((rect.width + cellSize * cellGap) / cellSize);
            int rows = Mathf.FloorToInt((rect.height + cellSize * cellGap) / cellSize);
            int lineCount = horizontal ? columns : rows;
            int litLines = Mathf.CeilToInt(lineCount * fillAmount - 0.0001f);
            for (int x = 0; x < columns; x++) {
                for (int y = 0; y < rows; y++) {
                    int line = horizontal ? x : y;
                    if (reverse)
                        line = lineCount - 1 - line;
                    if (line >= litLines)
                        continue;

                    float xMin = rect.xMin + x * cellSize + inset;
                    float yMin = rect.yMin + y * cellSize + inset;
                    int start = vertices.currentVertCount;
                    vertex.position = new Vector3(xMin, yMin);
                    vertices.AddVert(vertex);
                    vertex.position = new Vector3(xMin, yMin + dot);
                    vertices.AddVert(vertex);
                    vertex.position = new Vector3(xMin + dot, yMin + dot);
                    vertices.AddVert(vertex);
                    vertex.position = new Vector3(xMin + dot, yMin);
                    vertices.AddVert(vertex);
                    vertices.AddTriangle(start, start + 1, start + 2);
                    vertices.AddTriangle(start + 2, start + 3, start);
                }
            }
        }

        public void ModifyMesh(Mesh mesh) {
            using (var vertices = new UnityEngine.UI.VertexHelper(mesh)) {
                ModifyMesh(vertices);
                vertices.FillMesh(mesh);
            }
        }

        private void OnValidate() {
            FillAmount = fillAmount;
        }

        private void ApplyFill() {
            if (m_Image == null)
                m_Image = GetComponent<UnityEngine.UI.Image>();
            if (m_Image == null)
                return;

            m_Image.type = UnityEngine.UI.Image.Type.Filled;
            bool horizontal = direction == FillDirection.LeftToRight || direction == FillDirection.RightToLeft;
            m_Image.fillMethod = horizontal
                ? UnityEngine.UI.Image.FillMethod.Horizontal
                : UnityEngine.UI.Image.FillMethod.Vertical;
            m_Image.fillOrigin = direction == FillDirection.RightToLeft || direction == FillDirection.TopToBottom ? 1 : 0;
            m_Image.fillAmount = fillAmount;
            m_Image.SetVerticesDirty();
        }
    }
}
