using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private bool CreateCollisionPixelJob(Collision2D collision, in NativeArray<Color32> tempPixels, out NativeArray<TextureCollisionPoint> output,
            out JobHandle handle)
        {
            if (collision.contactCount == 0 || !tempPixels.IsCreated)
            {
                output = default;
                handle = default;
                return false;
            }
            
            ContactPoint2D contact = collision.GetContact(0);

            Sprite sprite = spriteRenderer.sprite;
            Texture2D texture = sprite.texture;
            Transform t = spriteRenderer.transform;

            Bounds bounds = sprite.bounds;
            Rect textureRect = sprite.textureRect;

            output = new NativeArray<TextureCollisionPoint>(
                1,
                Allocator.TempJob);

            var job = new TextureCollisionPointJob
            {
                WorldPoint = contact.point,
                Radius = 0.1f,
                AlphaThreshold = 1,

                WorldToLocal = t.worldToLocalMatrix,
                LocalToWorld = t.localToWorldMatrix,

                SpriteBoundsMin = new float2(
                    bounds.min.x,
                    bounds.min.y),

                SpriteBoundsSize = new float2(
                    bounds.size.x,
                    bounds.size.y),

                TextureRectMin = new int2(
                    Mathf.RoundToInt(textureRect.x),
                    Mathf.RoundToInt(textureRect.y)),

                TextureRectSize = new int2(
                    Mathf.RoundToInt(textureRect.width),
                    Mathf.RoundToInt(textureRect.height)),

                TextureWidth = texture.width,

                FlipX = spriteRenderer.flipX,
                FlipY = spriteRenderer.flipY,

                Pixels = tempPixels,
                Output = output
            };

            handle = job.Schedule();
            return true;
        }
    }
}