using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Keeps a height-lit ship sprite readable in the dark: texels never receive less than <see cref="minimumLight"/>,
    /// while brighter texels keep the full directional lighting and self-shadowing. Sits on the hull SpriteRenderer.
    /// </summary>
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class ShipLightFloor : MonoBehaviour
    {
        private static readonly int MinLightId = Shader.PropertyToID("_HeightLitMinLight");

        [SerializeField, Range(0f, 1f), Tooltip("Light the darkest texels are lifted to. 0: plain lighting; 1: never darker than unlit.")]
        private float minimumLight = 0.4f;

        private MaterialPropertyBlock m_Block;

        private void OnEnable() => Apply();

        private void OnValidate() => Apply();

        private void Apply()
        {
            if (!TryGetComponent(out SpriteRenderer spriteRenderer))
                return;
            m_Block ??= new MaterialPropertyBlock();
            spriteRenderer.GetPropertyBlock(m_Block);
            m_Block.SetFloat(MinLightId, minimumLight);
            spriteRenderer.SetPropertyBlock(m_Block);
        }
    }
}
