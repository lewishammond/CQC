using System.Collections.Generic;
using Shapes;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Game.UI.Logo
{
    /// <summary>
    /// Renders a hierarchy of Shapes into a pixel-art sprite: one texel per source unit, every pixel snapped to the
    /// nearest colour the shapes themselves use, so anti-aliased edges come out as hard palette pixels. The logo is
    /// authored as Shapes and rasterised on Start because the destruction system carves textures, not geometry.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    public sealed class ShapesRasterizer : MonoBehaviour
    {
        // Cleared to a colour no shape uses, then keyed out; works whether or not the renderer keeps alpha.
        [NoAutoStaticsCleanup] private static readonly Color32 s_KeyColour = new(255, 0, 255, 255);

        private const int Supersample = 4;

        [Tooltip("Root of the Shapes to rasterise. Its local units are pixels; scale it to set world pixel size.")]
        [SerializeField] private Transform source;
        [Tooltip("Pixel area of the source to capture, in its local units from its origin.")]
        [SerializeField] private Vector2Int size = new(64, 32);
        [SerializeField] private SpriteRenderer target;
        [Tooltip("Re-render the Shapes when play starts so edits to them show without a rebake.")]
        [SerializeField] private bool rasteriseOnPlay = true;

        public Transform Source { get => source; set => source = value; }
        public Vector2Int Size { get => size; set => size = value; }
        public SpriteRenderer Target { get => target; set => target = value; }

        // Start rather than Awake: Shapes build their per-instance meshes (polygons, polylines) in OnEnable.
        private void Start()
        {
            if (!rasteriseOnPlay || source == null || target == null)
                return;

            Texture2D texture = Rasterise();
            float pixelsPerUnit = 1f / source.lossyScale.y;
            target.sprite = Sprite.Create(texture, new Rect(0, 0, size.x, size.y), Vector2.zero, pixelsPerUnit, 0,
                SpriteMeshType.FullRect);
            source.gameObject.SetActive(false);
        }

        /// <summary>
        /// Renders the source to a new readable, point-filtered texture. The shapes are drawn at
        /// <see cref="Supersample"/> times the size; each output pixel takes the colour most of its samples snap to,
        /// so anti-aliased edges never leak blended colours into the pixel art.
        /// </summary>
        public Texture2D Rasterise()
        {
            List<Color32> palette = CollectColours();
            int width = size.x * Supersample;
            int height = size.y * Supersample;
            var renderTarget = RenderTexture.GetTemporary(width, height, 24, RenderTextureFormat.ARGB32,
                RenderTextureReadWrite.sRGB);

            var cameraObject = new GameObject("Shapes Raster Camera") { hideFlags = HideFlags.HideAndDontSave };
            var rasterCamera = cameraObject.AddComponent<Camera>();
            rasterCamera.enabled = false;
            rasterCamera.orthographic = true;
            rasterCamera.orthographicSize = size.y * source.lossyScale.y * 0.5f;
            rasterCamera.aspect = size.x / (float)size.y;
            rasterCamera.clearFlags = CameraClearFlags.SolidColor;
            rasterCamera.backgroundColor = s_KeyColour;
            rasterCamera.allowMSAA = false;
            rasterCamera.allowHDR = false;
            rasterCamera.nearClipPlane = 0.01f;
            rasterCamera.farClipPlane = 20f;
            Vector3 centre = source.TransformPoint(size.x * 0.5f, size.y * 0.5f, 0f);
            cameraObject.transform.SetPositionAndRotation(centre - source.forward * 10f, source.rotation);
            rasterCamera.targetTexture = renderTarget;
            rasterCamera.Render();
            rasterCamera.targetTexture = null;

            RenderTexture previous = RenderTexture.active;
            RenderTexture.active = renderTarget;
            var samples = new Texture2D(width, height, TextureFormat.RGBA32, false);
            samples.ReadPixels(new Rect(0, 0, width, height), 0, 0);
            RenderTexture.active = previous;
            RenderTexture.ReleaseTemporary(renderTarget);
            DestroyImmediate(cameraObject);

            Color32[] sampled = samples.GetPixels32();
            DestroyImmediate(samples);
            var pixels = new Color32[size.x * size.y];
            var votes = new Dictionary<int, int>();
            var snapped = new Dictionary<int, Color32>();
            for (int y = 0; y < size.y; y++)
            for (int x = 0; x < size.x; x++)
            {
                votes.Clear();
                int winner = 0;
                int winningVotes = 0;
                for (int sy = 0; sy < Supersample; sy++)
                for (int sx = 0; sx < Supersample; sx++)
                {
                    Color32 sample = Snap(sampled[(y * Supersample + sy) * width + x * Supersample + sx], palette);
                    int key = sample.a == 0 ? 0 : (sample.r << 16) | (sample.g << 8) | sample.b | (1 << 24);
                    snapped[key] = sample;
                    votes.TryGetValue(key, out int count);
                    votes[key] = ++count;
                    if (count > winningVotes)
                    {
                        winningVotes = count;
                        winner = key;
                    }
                }
                pixels[y * size.x + x] = snapped[winner];
            }

            var texture = new Texture2D(size.x, size.y, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                name = source.name,
            };
            texture.SetPixels32(pixels);
            texture.Apply();
            return texture;
        }

        private List<Color32> CollectColours()
        {
            var colours = new List<Color32> { s_KeyColour };
            foreach (ShapeRenderer shape in source.GetComponentsInChildren<ShapeRenderer>())
            {
                Color32 colour = shape.Color;
                colour.a = 255;
                if (!colours.Contains(colour))
                    colours.Add(colour);
            }
            return colours;
        }

        /// <summary>
        /// Treats each pixel as a shape colour blended over the key by its edge coverage: picks the colour whose blend
        /// line passes closest, keeps it where coverage is at least half and clears the pixel otherwise.
        /// </summary>
        private static Color32 Snap(Color32 pixel, List<Color32> palette)
        {
            var p = new Vector3(pixel.r, pixel.g, pixel.b);
            var key = new Vector3(s_KeyColour.r, s_KeyColour.g, s_KeyColour.b);
            Color32 best = default;
            float bestCoverage = 0f;
            float bestResidual = (p - key).sqrMagnitude;

            foreach (Color32 colour in palette)
            {
                var c = new Vector3(colour.r, colour.g, colour.b);
                Vector3 towards = c - key;
                if (towards.sqrMagnitude < 1f)
                    continue;

                float coverage = Mathf.Clamp01(Vector3.Dot(p - key, towards) / towards.sqrMagnitude);
                float residual = (p - (key + towards * coverage)).sqrMagnitude;
                if (residual < bestResidual)
                {
                    bestResidual = residual;
                    bestCoverage = coverage;
                    best = colour;
                }
            }
            return bestCoverage >= 0.5f ? best : default;
        }
    }
}
