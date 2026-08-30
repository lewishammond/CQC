using Unity.Collections;
using UnityEngine;
using UnityEngine.Experimental.Rendering;

namespace CQC.Game.Destruction
{
    internal class DestructionMap
    {
        
        public NativeArray<byte> m_DestructionMapBytes { get; private set; }
        public Vector2 textureRatio { get; private set; } = Vector2.zero;
        
        public DestructionMap(Texture2D tex, SpriteRenderer renderer)
        {
            if (tex.graphicsFormat != GraphicsFormat.R8_UNorm)
            {
                Debug.LogError("Texture is an invalid format it must be R8_UNorm");
            }

            if (!tex.isReadable)
            {
                Debug.LogError("Texture is not readable");
            }

            if (renderer.sprite.texture != null)
            {
                var ratio = textureRatio;
                ratio.x = tex.width / renderer.sprite.texture.width;
                textureRatio = ratio;
                var vector2 = textureRatio;
                vector2.y = tex.height / renderer.sprite.texture.height;
                textureRatio = vector2;
            }
        }
    }
}