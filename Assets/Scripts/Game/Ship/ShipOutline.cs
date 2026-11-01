using CQC.Game.UI.Palette;
using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Draws a thin unlit outline in the pilot's colour just outside the hull sprite, so the ship reads against busy
    /// backgrounds without flattening its lighting. Sits on the hull SpriteRenderer; the spawner calls
    /// <see cref="SetColour"/> with the player's (or bot's) colour.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShipOutline : MonoBehaviour
    {
        private static readonly int ColorId = Shader.PropertyToID("_OutlineColor");
        private static readonly int UVRectId = Shader.PropertyToID("_OutlineUVRect");
        private static readonly int TexelId = Shader.PropertyToID("_OutlineTexel");
        private static readonly int CenterId = Shader.PropertyToID("_OutlineCenter");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int EnabledId = Shader.PropertyToID("_OutlineEnabled");

        [SerializeField, Tooltip("Material using the CQC/ShipOutline shader.")]
        private Material outlineMaterial;

        [SerializeField, Range(1, 4), Tooltip("Outline width in screen pixels.")]
        private int thickness = 1;

        [SerializeField, Range(0f, 8f), Tooltip("Brightness of the outline colour; above 1 it starts to bloom.")]
        private float intensity = 1.5f;

        [SerializeField, Tooltip("Colour before the spawner assigns the pilot's. Superficial35 swatch.")]
        private Color colour = Superficial35Palette.White;

        private SpriteRenderer m_Hull;
        private SpriteRenderer m_Outline;
        private MaterialPropertyBlock m_Block;
        private Sprite m_AppliedSprite;
        private float m_AppliedAlpha = -1f;

        /// <summary>The pilot's colour the outline is drawn in.</summary>
        public Color Colour => colour;

        /// <summary>Sets the outline to <paramref name="pilotColour"/> (alpha is kept from the hull's tint).</summary>
        public void SetColour(Color pilotColour)
        {
            colour = pilotColour;
            Apply();
        }

        private void Awake()
        {
            m_Hull = GetComponent<SpriteRenderer>();
            m_Block = new MaterialPropertyBlock();

            var outline = new GameObject("Outline");
            outline.transform.SetParent(transform, false);
            m_Outline = outline.AddComponent<SpriteRenderer>();
            m_Outline.sharedMaterial = outlineMaterial;
            m_Outline.drawMode = SpriteDrawMode.Simple;
        }

        private void OnEnable()
        {
            m_AppliedSprite = null;
            Apply();
        }

        private void OnDisable()
        {
            if (m_Outline != null)
                m_Outline.enabled = false;
        }

        // The hull's sprite, tint, flip and visibility can change under other effects (death, respawn); follow them.
        private void LateUpdate()
        {
            bool visible = m_Hull.enabled && m_Hull.sprite != null && IsGloballyEnabled();
            if (m_Outline.enabled != visible)
                m_Outline.enabled = visible;
            if (!visible)
                return;

            m_Outline.flipX = m_Hull.flipX;
            m_Outline.flipY = m_Hull.flipY;
            m_Outline.sortingLayerID = m_Hull.sortingLayerID;
            // Below the engine flames (hull - 1); the outline never overlaps the hull, so drawing under it is free.
            m_Outline.sortingOrder = m_Hull.sortingOrder - 2;
            if (m_Hull.sprite != m_AppliedSprite || !Mathf.Approximately(m_Hull.color.a, m_AppliedAlpha))
                Apply();
        }

        // The "Enabled" tickbox on the shared outline material switches every ship's outline at once.
        private bool IsGloballyEnabled() => outlineMaterial != null && outlineMaterial.GetFloat(EnabledId) > 0.5f;

        private void OnValidate()
        {
            if (Application.isPlaying && m_Outline != null)
                Apply();
        }

        private void Apply()
        {
            if (m_Hull == null || m_Outline == null)
                return;

            Sprite sprite = m_Hull.sprite;
            m_Outline.sprite = sprite;
            m_AppliedSprite = sprite;
            m_AppliedAlpha = m_Hull.color.a;
            if (sprite == null)
                return;

            Texture2D texture = sprite.texture;
            Rect rect = sprite.textureRect;
            var texel = new Vector2(1f / texture.width, 1f / texture.height);

            m_Outline.GetPropertyBlock(m_Block);
            m_Block.SetTexture(MainTexId, texture);
            m_Block.SetColor(ColorId, new Color(colour.r * intensity, colour.g * intensity, colour.b * intensity, m_AppliedAlpha));
            m_Block.SetVector(UVRectId, new Vector4(rect.xMin * texel.x, rect.yMin * texel.y, rect.xMax * texel.x, rect.yMax * texel.y));
            m_Block.SetVector(TexelId, new Vector4(texel.x, texel.y, 1f / sprite.pixelsPerUnit, thickness));
            m_Block.SetVector(CenterId, sprite.bounds.center);
            m_Outline.SetPropertyBlock(m_Block);
        }
    }
}
