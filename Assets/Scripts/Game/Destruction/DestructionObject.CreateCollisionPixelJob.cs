using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        private bool CreateCollisionPixelJob(
            Vector2 worldPoint,
            in NativeArray<Color32> tempPixels,
            JobHandle dependency,
            out NativeArray<TextureCollisionPoint> output,
            out JobHandle handle)
        {
            if (!tempPixels.IsCreated)
            {
                output = default;
                handle = default;
                return false;
            }

            Sprite sprite = spriteRenderer.sprite;
            Texture2D texture = sprite.texture;
            Transform t = spriteRenderer.transform;

            Bounds bounds = sprite.bounds;
            Rect textureRect = sprite.textureRect;

            output = new NativeArray<TextureCollisionPoint>(
                1,
                Allocator.Persistent);

            var job = new TextureCollisionPointJob
            {
                WorldPoint = worldPoint,
                Radius =
                    settings.CollisionSearchRadius * DestructionMultiplier,
                AlphaThreshold = settings.AlphaThreshold,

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

            handle = job.Schedule(dependency);
            return true;
        }
    }
}
