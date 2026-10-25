using System;
using System.Collections.Generic;
using CQC.Game.Physics;
using Unity.Collections;
using Unity.Mathematics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    /// <summary>A Physics Area built from closed outline paths, where a path inside another path is a hole.</summary>
    [AddComponentMenu("Physics 2D (Core)/Outline Area")]
    public sealed class OutlineArea : PhysicsArea
    {
        [SerializeField] private List<Vector2> vertices = new();
        [SerializeField] private List<Vector2Int> pathRanges = new();

        [SerializeField, Min(0f)]
        [Tooltip("The rounded skin added around every polygon, in world units. The Transform scale does not change it.")]
        private float radius = PhysicsDefaults2D.PolygonRadius;

        public int PathCount => pathRanges.Count;

        public float Radius
        {
            get => radius;
            set => radius = Mathf.Max(0f, value);
        }

        public void ClearPaths()
        {
            vertices.Clear();
            pathRanges.Clear();
        }

        /// <summary>Copies the current paths into the given lists, e.g. to put them back later with <see cref="SetPaths(List{Vector2}, List{Vector2Int})"/>.</summary>
        public void GetPaths(List<Vector2> pathVertices, List<Vector2Int> ranges)
        {
            pathVertices.Clear();
            pathVertices.AddRange(vertices);
            ranges.Clear();
            ranges.AddRange(pathRanges);
        }

        public void SetPaths(List<Vector2> pathVertices, List<Vector2Int> ranges)
        {
            ClearPaths();
            vertices.AddRange(pathVertices);
            pathRanges.AddRange(ranges);
        }

        public void AddPath(ReadOnlySpan<Vector2> path)
        {
            pathRanges.Add(new Vector2Int(vertices.Count, path.Length));
            foreach (Vector2 point in path)
                vertices.Add(point);
        }

        public void SetPaths(NativeList<float2> pathVertices, NativeList<int2> ranges)
        {
            ClearPaths();
            for (int pathIndex = 0; pathIndex < ranges.Length; pathIndex++)
            {
                int2 range = ranges[pathIndex];
                pathRanges.Add(new Vector2Int(vertices.Count, range.y));
                for (int pointIndex = 0; pointIndex < range.y; pointIndex++)
                {
                    float2 point = pathVertices[range.x + pointIndex];
                    vertices.Add(new Vector2(point.x, point.y));
                }
            }
        }

        protected override void GenerateShapes(PhysicsBody body, Matrix4x4 relative, bool applyScaleRadius, PhysicsShapeDefinition shapeDefinition, NativeList<PhysicsShape> shapes)
        {
            if (pathRanges.Count == 0)
                return;

            using PhysicsComposer composer = PhysicsComposer.Create();
            using var path = new NativeList<Vector2>(Allocator.Temp);
            foreach (Vector2Int range in pathRanges)
            {
                if (range.y < 3)
                    continue;

                path.Clear();
                for (int i = 0; i < range.y; i++)
                    path.Add(vertices[range.x + i]);

                composer.AddLayer(path.AsArray().AsReadOnlySpan(), PhysicsTransform.identity, PhysicsComposer.Operation.XOR);
            }

            NativeArray<PolygonGeometry> polygons = composer.CreatePolygonGeometry(Vector2.one, Allocator.Temp);
            if (!polygons.IsCreated || polygons.Length == 0)
                return;

            PolygonGeometry.Transform(polygons.AsSpan(), relative, applyScaleRadius);

            // The skin is in body space so that it does not grow with the Transform scale, like the built-in contact offset.
            for (int i = 0; i < polygons.Length; i++)
            {
                PolygonGeometry polygon = polygons[i];
                polygon.radius = radius;
                polygons[i] = polygon;
            }

            // isValid also rejects edges shorter than PhysicsWorld.minPolygonEdgeLength, which pixel outlines often have.
            using var validPolygons = new NativeList<PolygonGeometry>(polygons.Length, Allocator.Temp);
            foreach (PolygonGeometry polygon in polygons)
            {
                if (polygon.count >= 3)
                    validPolygons.Add(polygon);
            }

            polygons.Dispose();
            if (validPolygons.Length == 0)
                return;

            NativeArray<PhysicsShape> created = body.CreateShapeBatch(validPolygons.AsArray().AsReadOnlySpan(), shapeDefinition);
            if (!created.IsCreated)
                return;

            shapes.AddRange(created);
            created.Dispose();
        }
    }
}
