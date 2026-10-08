using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>Dev-only: a solid palette-coloured box sprite for harness obstacles, sized to match its collider.</summary>
    [ExecuteAlways]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShipPlaytestBlock : MonoBehaviour
    {
        [SerializeField] private Vector2 size = Vector2.one;
        [SerializeField] private bool accent;

        private Sprite m_Sprite;

        public Vector2 Size => size;

        public void Configure(Vector2 blockSize, bool isAccent)
        {
            size = blockSize;
            accent = isAccent;
            ApplyDeferred();
        }

        // Sprite size changes are illegal during the Awake/OnEnable phase, so they happen in Start or on the next editor tick.
        private void OnEnable()
        {
            if (!Application.isPlaying)
                ApplyDeferred();
        }

        private void Start() => Apply();

        private void ApplyDeferred()
        {
#if UNITY_EDITOR
            UnityEditor.EditorApplication.delayCall += () =>
            {
                if (this != null && isActiveAndEnabled)
                    Apply();
            };
#endif
        }

        private void OnValidate() => ApplyDeferred();

        private void Apply()
        {
            if (m_Sprite == null)
            {
                Texture2D white = Texture2D.whiteTexture;
                m_Sprite = Sprite.Create(white, new Rect(0, 0, white.width, white.height), new Vector2(0.5f, 0.5f), white.width, 0, SpriteMeshType.FullRect);
                m_Sprite.hideFlags = HideFlags.HideAndDontSave;
            }

            var spriteRenderer = GetComponent<SpriteRenderer>();
            spriteRenderer.sprite = m_Sprite;
            spriteRenderer.drawMode = SpriteDrawMode.Sliced;
            spriteRenderer.size = size;
            spriteRenderer.color = accent ? Superficial35Palette.Violet : Superficial35Palette.Charcoal;
        }

        private void OnDisable()
        {
            if (m_Sprite == null)
                return;
            if (Application.isPlaying)
                Destroy(m_Sprite);
            else
                DestroyImmediate(m_Sprite);
            m_Sprite = null;
        }
    }
}
