using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>
    /// Dev-only: a tiled reference grid for the movement harness (minor line every 2 units, major every 10) so speed
    /// and drift read clearly on screen. Generated at runtime, so the scene needs no art assets.
    /// </summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShipPlaytestGrid : MonoBehaviour
    {
        private const int k_TilePixels = 50;
        private const float k_TileUnits = 10f;

        [SerializeField] private Vector2 size = new(400f, 400f);

        private Texture2D m_Texture;
        private Sprite m_Sprite;

        // Sprite size changes are illegal during the Awake/OnEnable phase, so they happen in Start or on the next editor tick.
        private void OnEnable()
        {
            if (Application.isPlaying)
                return;
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled)
                    Build();
            };
#endif
        }

        private void Start() => Build();

        private void Build()
        {
            if (m_Sprite != null)
                return;

            m_Texture = new Texture2D(k_TilePixels, k_TilePixels, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Repeat,
                hideFlags = HideFlags.HideAndDontSave
            };

            Color background = Superficial35Palette.Black;
            Color minor = Superficial35Palette.Ink;
            Color major = Superficial35Palette.Indigo;
            var pixels = new Color[k_TilePixels * k_TilePixels];
            int minorEvery = k_TilePixels / 5;
            for (int y = 0; y < k_TilePixels; y++)
            {
                for (int x = 0; x < k_TilePixels; x++)
                {
                    Color colour = background;
                    if (x % minorEvery == 0 || y % minorEvery == 0)
                        colour = minor;
                    if (x == 0 || y == 0)
                        colour = major;
                    pixels[y * k_TilePixels + x] = colour;
                }
            }

            m_Texture.SetPixels(pixels);
            m_Texture.Apply();

            m_Sprite = Sprite.Create(m_Texture, new Rect(0, 0, k_TilePixels, k_TilePixels), new Vector2(0.5f, 0.5f),
                k_TilePixels / k_TileUnits, 0, SpriteMeshType.FullRect);
            m_Sprite.hideFlags = HideFlags.HideAndDontSave;

            var spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.sprite = m_Sprite;
            spriteRenderer.drawMode = SpriteDrawMode.Tiled;
            spriteRenderer.size = size;
            // The Background sorting layer sits beneath SpeedLines, so the grid stays under the speed lines.
            spriteRenderer.sortingLayerName = "Background";
            spriteRenderer.sortingOrder = -1000;

            // The Background layer keeps the grid out of the speed lines' occlusion mask, which would otherwise
            // treat the whole view as solid. Only at play time, so opening the scene doesn't dirty it.
            var backgroundLayer = LayerMask.NameToLayer("Background");
            if (Application.isPlaying && backgroundLayer >= 0)
                gameObject.layer = backgroundLayer;
        }

        private void OnDisable()
        {
            var spriteRenderer = GetComponent<SpriteRenderer>();
            if (spriteRenderer != null)
                spriteRenderer.sprite = null;
            DestroyGenerated(m_Sprite);
            DestroyGenerated(m_Texture);
        }

        private static void DestroyGenerated(Object generated)
        {
            if (generated == null)
                return;
            if (Application.isPlaying)
                Destroy(generated);
            else
                DestroyImmediate(generated);
        }
    }
}
