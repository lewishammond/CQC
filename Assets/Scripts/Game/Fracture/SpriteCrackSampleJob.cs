using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace CQC.Game.Fracture
{
    /// <summary>
    /// Samples world-space points from internal boundaries between fracture
    /// labels. Points are greedily spaced to avoid over-spawning break VFX.
    /// </summary>
    [BurstCompile]
    public struct SpriteCrackSampleJob : IJob
    {
        [ReadOnly] public NativeArray<int> Labels;
        [ReadOnly] public int Width;
        [ReadOnly] public int Height;
        [ReadOnly] public float2 SpriteBoundsMin;
        [ReadOnly] public float2 SpriteBoundsSize;
        [ReadOnly] public float4x4 LocalToWorld;
        [ReadOnly] public float MinimumWorldSpacing;

        public NativeList<float2> WorldPositions;

        public void Execute()
        {
            WorldPositions.Clear();
            if (!Labels.IsCreated ||
                !WorldPositions.IsCreated ||
                Width <= 0 ||
                Height <= 0 ||
                Labels.Length < Width * Height)
            {
                return;
            }

            for (int y = 0; y < Height; y++)
            {
                for (int x = 0; x < Width; x++)
                {
                    int index = y * Width + x;
                    int label = Labels[index];
                    if (label < 0)
                        continue;

                    if (x + 1 < Width)
                    {
                        int rightLabel = Labels[index + 1];
                        if (rightLabel >= 0 && rightLabel != label)
                        {
                            TryAdd(new float2(
                                (x + 1f) / Width,
                                (y + 0.5f) / Height));
                        }
                    }

                    if (y + 1 < Height)
                    {
                        int upperLabel = Labels[index + Width];
                        if (upperLabel >= 0 && upperLabel != label)
                        {
                            TryAdd(new float2(
                                (x + 0.5f) / Width,
                                (y + 1f) / Height));
                        }
                    }
                }
            }
        }

        private void TryAdd(float2 normalizedPosition)
        {
            float2 local = SpriteBoundsMin +
                normalizedPosition * SpriteBoundsSize;
            float2 world = math.transform(
                LocalToWorld,
                new float3(local, 0f)).xy;
            float minimumDistanceSquared =
                MinimumWorldSpacing * MinimumWorldSpacing;

            for (int i = 0; i < WorldPositions.Length; i++)
            {
                if (math.distancesq(WorldPositions[i], world) <
                    minimumDistanceSquared)
                {
                    return;
                }
            }

            WorldPositions.Add(world);
        }
    }
}
