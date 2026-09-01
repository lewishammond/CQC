using UnityEngine;
using UnityEngine.UI;

namespace CQC.Game.Loading
{
    [ExecuteAlways]
    [DisallowMultipleComponent]
    [RequireComponent(typeof(Image))]
    public sealed class PixelatedLoadingBarImage : MonoBehaviour
    {
        private static readonly int DonePercentId = Shader.PropertyToID("_DonePercent");
        private static readonly int RowsId = Shader.PropertyToID("_Rows");
        private static readonly int AspectRatioId = Shader.PropertyToID("_AspectRatio");
        private static readonly int FrontierWidthId = Shader.PropertyToID("_FrontierWidth");
        private static readonly int PixelFillId = Shader.PropertyToID("_PixelFill");
        private static readonly int TrackAlphaId = Shader.PropertyToID("_TrackAlpha");
        private static readonly int FillColorId = Shader.PropertyToID("_FillColor");
        private static readonly int FrontierColorId = Shader.PropertyToID("_FrontierColor");
        private static readonly int CompleteId = Shader.PropertyToID("_Complete");
        private static readonly int FailedId = Shader.PropertyToID("_Failed");
        private static readonly int CompleteColorId = Shader.PropertyToID("_CompleteColor");
        private static readonly int FailedColorId = Shader.PropertyToID("_FailedColor");

        [SerializeField] private Material sourceMaterial;
        [SerializeField, Range(0f, 100f)] private float donePercent = 50f;
        [SerializeField, Range(1, 64)] private int rows = 3;
        [SerializeField, Range(1f, 16f)] private float frontierWidth = 4f;
        [SerializeField, Range(0.1f, 0.95f)] private float pixelFill = 0.48f;
        [SerializeField, Range(0f, 1f)] private float trackAlpha = 0.12f;

        [Header("Animation")]
        [SerializeField, Min(0.01f)] private float progressSmoothTime = 0.2f;
        [SerializeField] private bool useUnscaledTime = true;

        [Header("State")]
        [SerializeField] private bool complete;
        [SerializeField] private bool failed;

        [Header("Colours")]
        [ColorUsage(true, true)]
        [SerializeField] private Color fillColor = new(0.08f, 0.78f, 0.96f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] private Color frontierColor = new(0.55f, 1f, 1f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] private Color completeColor = new(0.25f, 1f, 0.45f, 1f);
        [ColorUsage(true, true)]
        [SerializeField] private Color failedColor = new(1f, 0.08f, 0.06f, 1f);

        private Image m_Image;
        private Material m_RuntimeMaterial;
        private float m_DisplayedPercent;
        private float m_ProgressVelocity;
        private bool m_HasDisplayedPercent;

        public float DonePercent
        {
            get => donePercent;
            set
            {
                donePercent = Mathf.Clamp(value, 0f, 100f);

                if (!Application.isPlaying)
                    SetDisplayedPercentImmediate(donePercent);

                ApplyProperties();
            }
        }

        public int Rows
        {
            get => rows;
            set
            {
                rows = Mathf.Clamp(value, 1, 64);
                ApplyProperties();
            }
        }

        public float DisplayedPercent => m_HasDisplayedPercent ? m_DisplayedPercent : donePercent;

        public float DisplayedProgress01 => DisplayedPercent * 0.01f;

        public bool Complete
        {
            get => complete;
            set
            {
                complete = value;
                ApplyProperties();
            }
        }

        public bool Failed
        {
            get => failed;
            set
            {
                failed = value;
                ApplyProperties();
            }
        }

        private void OnEnable()
        {
            SetDisplayedPercentImmediate(donePercent);
            EnsureMaterial();
            ApplyProperties();
        }

        private void Update()
        {
            if (!Application.isPlaying || !m_HasDisplayedPercent)
                return;

            var deltaTime = useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;
            if (deltaTime <= 0f || Mathf.Approximately(m_DisplayedPercent, donePercent))
                return;

            var previousPercent = m_DisplayedPercent;
            m_DisplayedPercent = Mathf.SmoothDamp(
                m_DisplayedPercent,
                donePercent,
                ref m_ProgressVelocity,
                progressSmoothTime,
                Mathf.Infinity,
                deltaTime);

            if (Mathf.Abs(m_DisplayedPercent - donePercent) < 0.001f)
            {
                m_DisplayedPercent = donePercent;
                m_ProgressVelocity = 0f;
            }

            if (!Mathf.Approximately(previousPercent, m_DisplayedPercent))
                ApplyProperties();
        }

        private void OnDisable()
        {
            if (m_Image != null && m_Image.material == m_RuntimeMaterial)
                m_Image.material = sourceMaterial;

            DestroyRuntimeMaterial();
        }

        private void OnValidate()
        {
            donePercent = Mathf.Clamp(donePercent, 0f, 100f);
            rows = Mathf.Clamp(rows, 1, 64);
            frontierWidth = Mathf.Clamp(frontierWidth, 1f, 16f);
            pixelFill = Mathf.Clamp(pixelFill, 0.1f, 0.95f);
            trackAlpha = Mathf.Clamp01(trackAlpha);
            progressSmoothTime = Mathf.Max(0.01f, progressSmoothTime);

            if (!Application.isPlaying)
                SetDisplayedPercentImmediate(donePercent);

            if (!isActiveAndEnabled)
                return;

            EnsureMaterial();
            ApplyProperties();
        }

        private void OnRectTransformDimensionsChange()
        {
            if (isActiveAndEnabled)
                ApplyProperties();
        }

        public void SetProgress01(float progress)
        {
            DonePercent = Mathf.Clamp01(progress) * 100f;
        }

        public void SetState(float progress, bool isComplete, bool hasFailed)
        {
            donePercent = Mathf.Clamp01(progress) * 100f;
            complete = isComplete;
            failed = hasFailed;

            if (!Application.isPlaying)
                SetDisplayedPercentImmediate(donePercent);

            ApplyProperties();
        }

        public void SetStateImmediate(float progress, bool isComplete, bool hasFailed)
        {
            donePercent = Mathf.Clamp01(progress) * 100f;
            complete = isComplete;
            failed = hasFailed;
            SetDisplayedPercentImmediate(donePercent);
            ApplyProperties();
        }

        private void EnsureMaterial()
        {
            if (m_Image == null)
                m_Image = GetComponent<Image>();

            if (m_RuntimeMaterial != null || sourceMaterial == null)
                return;

            m_RuntimeMaterial = new Material(sourceMaterial)
            {
                name = $"{sourceMaterial.name} ({name})",
                hideFlags = HideFlags.HideAndDontSave
            };
            m_Image.material = m_RuntimeMaterial;
        }

        private void ApplyProperties()
        {
            EnsureMaterial();
            if (m_RuntimeMaterial == null || m_Image == null)
                return;

            var rect = m_Image.rectTransform.rect;
            var height = Mathf.Max(Mathf.Abs(rect.height), 0.0001f);
            var aspectRatio = Mathf.Max(Mathf.Abs(rect.width) / height, 0.01f);

            m_RuntimeMaterial.SetFloat(DonePercentId, DisplayedPercent);
            m_RuntimeMaterial.SetFloat(RowsId, rows);
            m_RuntimeMaterial.SetFloat(AspectRatioId, aspectRatio);
            m_RuntimeMaterial.SetFloat(FrontierWidthId, frontierWidth);
            m_RuntimeMaterial.SetFloat(PixelFillId, pixelFill);
            m_RuntimeMaterial.SetFloat(TrackAlphaId, trackAlpha);
            m_RuntimeMaterial.SetColor(FillColorId, fillColor);
            m_RuntimeMaterial.SetColor(FrontierColorId, frontierColor);
            m_RuntimeMaterial.SetFloat(CompleteId, complete ? 1f : 0f);
            m_RuntimeMaterial.SetFloat(FailedId, failed ? 1f : 0f);
            m_RuntimeMaterial.SetColor(CompleteColorId, completeColor);
            m_RuntimeMaterial.SetColor(FailedColorId, failedColor);
            m_Image.SetMaterialDirty();
        }

        private void SetDisplayedPercentImmediate(float value)
        {
            m_DisplayedPercent = Mathf.Clamp(value, 0f, 100f);
            m_ProgressVelocity = 0f;
            m_HasDisplayedPercent = true;
        }

        private void DestroyRuntimeMaterial()
        {
            if (m_RuntimeMaterial == null)
                return;

            if (Application.isPlaying)
                Destroy(m_RuntimeMaterial);
            else
                DestroyImmediate(m_RuntimeMaterial);

            m_RuntimeMaterial = null;
        }
    }
}
