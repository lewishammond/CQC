using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>
    /// Traces collider contours around opaque sprite pixels. The job emits
    /// flattened local-space vertices and (start, count) ranges for each path.
    /// </summary>
    [BurstCompile]
    public struct PixelColliderPathJob : IJob
    {
        private const byte AlphaThreshold = 1;
        private const int DirectionCount = 4;

        [ReadOnly] public NativeArray<Color32> Pixels;
        [ReadOnly] public int TextureWidth;
        [ReadOnly] public int TextureHeight;
        [ReadOnly] public int2 TextureRectMin;
        [ReadOnly] public int2 TextureRectSize;
        [ReadOnly] public float2 SpriteBoundsMin;
        [ReadOnly] public float2 SpriteBoundsSize;
        [ReadOnly] public bool FlipX;
        [ReadOnly] public bool FlipY;

        /// <summary>One outgoing-edge bit mask per sprite-grid vertex.</summary>
        public NativeArray<byte> Edges;

        /// <summary>Scratch storage for one contour in sprite-grid coordinates.</summary>
        public NativeList<int2> TraceVertices;

        /// <summary>Flattened collider vertices in sprite-local coordinates.</summary>
        public NativeList<float2> ColliderVertices;

        /// <summary>Start and vertex count for each collider path.</summary>
        public NativeList<int2> PathRanges;

        public void Execute()
        {
            ColliderVertices.Clear();
            PathRanges.Clear();
            TraceVertices.Clear();

            if (!Pixels.IsCreated ||
                !Edges.IsCreated ||
                !TraceVertices.IsCreated ||
                !ColliderVertices.IsCreated ||
                !PathRanges.IsCreated ||
                TextureWidth <= 0 ||
                TextureHeight <= 0 ||
                !math.all(TextureRectSize > 0) ||
                !math.all(SpriteBoundsSize > 0f))
            {
                return;
            }

            int gridWidth = TextureRectSize.x + 1;
            int gridHeight = TextureRectSize.y + 1;
            int requiredEdgeCount = gridWidth * gridHeight;

            if (Edges.Length < requiredEdgeCount)
                return;

            for (int i = 0; i < requiredEdgeCount; i++)
                Edges[i] = 0;

            BuildBoundaryEdges(gridWidth);

            while (TryFindFirstEdge(
                       requiredEdgeCount,
                       gridWidth,
                       out int2 startVertex,
                       out int startDirection))
            {
                TraceContour(startVertex, startDirection, gridWidth);
                AppendSimplifiedPath();
            }
        }

        private void BuildBoundaryEdges(int gridWidth)
        {
            for (int y = 0; y < TextureRectSize.y; y++)
            {
                for (int x = 0; x < TextureRectSize.x; x++)
                {
                    if (!IsOpaque(x, y))
                        continue;

                    if (!IsOpaque(x, y - 1))
                        AddEdge(new int2(x, y), 0, gridWidth);

                    if (!IsOpaque(x + 1, y))
                        AddEdge(new int2(x + 1, y), 1, gridWidth);

                    if (!IsOpaque(x, y + 1))
                        AddEdge(new int2(x + 1, y + 1), 2, gridWidth);

                    if (!IsOpaque(x - 1, y))
                        AddEdge(new int2(x, y + 1), 3, gridWidth);
                }
            }
        }

        private bool IsOpaque(int spriteX, int spriteY)
        {
            if (spriteX < 0 ||
                spriteX >= TextureRectSize.x ||
                spriteY < 0 ||
                spriteY >= TextureRectSize.y)
            {
                return false;
            }

            int textureX = TextureRectMin.x +
                (FlipX ? TextureRectSize.x - 1 - spriteX : spriteX);
            int textureY = TextureRectMin.y +
                (FlipY ? TextureRectSize.y - 1 - spriteY : spriteY);

            if (textureX < 0 ||
                textureX >= TextureWidth ||
                textureY < 0 ||
                textureY >= TextureHeight)
            {
                return false;
            }

            int pixelIndex = textureY * TextureWidth + textureX;
            return (uint)pixelIndex < (uint)Pixels.Length &&
                Pixels[pixelIndex].a >= AlphaThreshold;
        }

        private void AddEdge(int2 start, int direction, int gridWidth)
        {
            int vertexIndex = start.y * gridWidth + start.x;
            Edges[vertexIndex] =
                (byte)(Edges[vertexIndex] | 1 << direction);
        }

        private bool TryFindFirstEdge(
            int vertexCount,
            int gridWidth,
            out int2 vertex,
            out int direction)
        {
            for (int vertexIndex = 0;
                 vertexIndex < vertexCount;
                 vertexIndex++)
            {
                byte edgeMask = Edges[vertexIndex];
                if (edgeMask == 0)
                    continue;

                vertex = new int2(
                    vertexIndex % gridWidth,
                    vertexIndex / gridWidth);

                for (direction = 0;
                     direction < DirectionCount;
                     direction++)
                {
                    if ((edgeMask & 1 << direction) != 0)
                        return true;
                }
            }

            vertex = default;
            direction = -1;
            return false;
        }

        private void TraceContour(
            int2 startVertex,
            int startDirection,
            int gridWidth)
        {
            TraceVertices.Clear();
            int2 currentVertex = startVertex;
            int currentDirection = startDirection;
            int maxEdgeCount = TextureRectSize.x * TextureRectSize.y * 4;

            for (int edgeCount = 0;
                 edgeCount < maxEdgeCount;
                 edgeCount++)
            {
                TraceVertices.Add(currentVertex);
                RemoveEdge(currentVertex, currentDirection, gridWidth);
                currentVertex += DirectionVector(currentDirection);

                if (math.all(currentVertex == startVertex))
                    return;

                currentDirection = FindNextDirection(
                    currentVertex,
                    currentDirection,
                    gridWidth);

                if (currentDirection < 0)
                {
                    TraceVertices.Clear();
                    return;
                }
            }

            TraceVertices.Clear();
        }

        private void RemoveEdge(int2 start, int direction, int gridWidth)
        {
            int vertexIndex = start.y * gridWidth + start.x;
            Edges[vertexIndex] =
                (byte)(Edges[vertexIndex] & ~(1 << direction));
        }

        private int FindNextDirection(
            int2 vertex,
            int incomingDirection,
            int gridWidth)
        {
            int vertexIndex = vertex.y * gridWidth + vertex.x;
            byte edgeMask = Edges[vertexIndex];
            int bestDirection = -1;
            int bestPriority = int.MinValue;

            for (int direction = 0;
                 direction < DirectionCount;
                 direction++)
            {
                if ((edgeMask & 1 << direction) == 0)
                    continue;

                int turn = (direction - incomingDirection + 4) & 3;
                int priority = turn switch
                {
                    1 => 3, // left
                    0 => 2, // straight
                    3 => 1, // right
                    _ => 0  // back
                };

                if (priority <= bestPriority)
                    continue;

                bestPriority = priority;
                bestDirection = direction;
            }

            return bestDirection;
        }

        private void AppendSimplifiedPath()
        {
            if (TraceVertices.Length < 3)
                return;

            int outputStart = ColliderVertices.Length;

            for (int i = 0; i < TraceVertices.Length; i++)
            {
                int2 previous =
                    TraceVertices[(i - 1 + TraceVertices.Length) % TraceVertices.Length];
                int2 current = TraceVertices[i];
                int2 next = TraceVertices[(i + 1) % TraceVertices.Length];
                int2 incoming = current - previous;
                int2 outgoing = next - current;
                int cross = incoming.x * outgoing.y - incoming.y * outgoing.x;

                if (cross == 0)
                    continue;

                float2 normalized =
                    (float2)current / (float2)TextureRectSize;
                ColliderVertices.Add(
                    SpriteBoundsMin + normalized * SpriteBoundsSize);
            }

            int outputCount = ColliderVertices.Length - outputStart;
            if (outputCount >= 3)
            {
                PathRanges.Add(new int2(outputStart, outputCount));
                return;
            }

            ColliderVertices.ResizeUninitialized(outputStart);
        }

        private static int2 DirectionVector(int direction)
        {
            return direction switch
            {
                0 => new int2(1, 0),
                1 => new int2(0, 1),
                2 => new int2(-1, 0),
                _ => new int2(0, -1)
            };
        }
    }
}
