using System.Collections.Generic;
using Unity.Burst;
using Unity.Collections;
using UnityEngine;
using Unity.Jobs;

namespace CQC.Game.ParticleSim
{
    /// <summary>
    /// One immutable, per-physics-tick representation of the 2D collider world.
    /// All spawners read this same data from their Burst jobs.
    /// </summary>
    internal static class ParticleCollisionWorld2D
    {
        private const float k_DefaultDiscoveryInterval = 0.5f;

        private static readonly HashSet<Spawner> s_Spawners = new();
        private static readonly List<Spawner> s_RefreshSpawners = new(32);
        private static readonly List<Collider2D> s_Colliders = new(32);
        private static readonly List<uint> s_ShapeHashes = new(32);
        private static readonly List<Matrix4x4> s_Matrices = new(32);
        private static PhysicsShapeGroup2D s_PhysicsShapeGroup = new(32, 128);
        private static NativeArray<Spawner.CollisionShapeData> s_Shapes;
        private static NativeArray<Vector2> s_Vertices;
        private static int s_ShapeCount;
        private static float s_LastRefreshFixedTime = float.NegativeInfinity;
        private static float s_NextDiscoveryTime;
        private static bool s_Dirty = true;
        private static int s_CollisionMask;
        private static JobHandle s_SnapshotHandle;

        internal static NativeArray<Spawner.CollisionShapeData> Shapes => s_Shapes;
        internal static NativeArray<Vector2> Vertices => s_Vertices;
        internal static int ShapeCount => s_ShapeCount;
        internal static JobHandle SnapshotHandle => s_SnapshotHandle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Reset()
        {
            if (s_Shapes.IsCreated) s_Shapes.Dispose();
            if (s_Vertices.IsCreated) s_Vertices.Dispose();
            s_Spawners.Clear();
            s_Colliders.Clear();
            s_ShapeHashes.Clear();
            s_Matrices.Clear();
            s_PhysicsShapeGroup = new PhysicsShapeGroup2D(32, 128);
            s_Shapes = new NativeArray<Spawner.CollisionShapeData>(32, Allocator.Persistent);
            s_Vertices = new NativeArray<Vector2>(128, Allocator.Persistent);
            s_ShapeCount = 0;
            s_LastRefreshFixedTime = float.NegativeInfinity;
            s_NextDiscoveryTime = 0f;
            s_Dirty = true;
            s_CollisionMask = 0;
            s_SnapshotHandle = default;
        }

        internal static void Register(Spawner spawner) => s_Spawners.Add(spawner);
        internal static void Unregister(Spawner spawner) => s_Spawners.Remove(spawner);

        internal static void Refresh(bool force = false)
        {
            var fixedTime = Time.fixedTime;
            if (!force && Mathf.Approximately(fixedTime, s_LastRefreshFixedTime))
                return;

            // The prior build may still be transforming vertices on a worker thread.
            // It must finish before its buffers are inspected, resized, or overwritten.
            s_SnapshotHandle.Complete();

            var collisionMask = GetCentralCollisionMask();
            if (collisionMask != s_CollisionMask)
            {
                s_CollisionMask = collisionMask;
                s_Dirty = true;
            }

            // The snapshot is read by every spawner job. Complete all of them before it is replaced.
            // Completing a final particle may return its spawner to its pool and unregister it.
            // Iterate a stable copy rather than enumerating the registry directly.
            s_RefreshSpawners.Clear();
            s_RefreshSpawners.AddRange(s_Spawners);
            for (var i = 0; i < s_RefreshSpawners.Count; i++)
            {
                var spawner = s_RefreshSpawners[i];
                if (spawner != null && spawner.isActiveAndEnabled && spawner.EnableCollisions)
                    spawner.CompleteSimulationForCollisionSnapshot();
            }

            if (force || s_Dirty || Time.unscaledTime >= s_NextDiscoveryTime)
                Discover();

            if (GeometryChanged(out var requiresDiscovery))
            {
                if (requiresDiscovery)
                    Discover();
                s_Dirty = true;
            }

            if (s_Dirty)
                Rebuild();

            s_LastRefreshFixedTime = fixedTime;
        }

        private static void Discover()
        {
            s_Colliders.Clear();
            s_ShapeHashes.Clear();
            s_Matrices.Clear();
            var colliders = Object.FindObjectsByType<Collider2D>();
            for (var i = 0; i < colliders.Length; i++)
            {
                var collider = colliders[i];
                if (!collider.enabled || collider.isTrigger || collider.shapeCount == 0 ||
                    (collider.compositeOperation != Collider2D.CompositeOperation.None &&
                     collider is not CompositeCollider2D) ||
                    (s_CollisionMask & (1 << collider.gameObject.layer)) == 0)
                    continue;

                s_Colliders.Add(collider);
                s_ShapeHashes.Add(uint.MaxValue);
                s_Matrices.Add(default);
            }

            s_NextDiscoveryTime = Time.unscaledTime + k_DefaultDiscoveryInterval;
            s_Dirty = true;
        }

        private static bool GeometryChanged(out bool requiresDiscovery)
        {
            requiresDiscovery = false;
            if (s_Dirty)
                return true;

            for (var i = 0; i < s_Colliders.Count; i++)
            {
                var collider = s_Colliders[i];
                if (!collider || !collider.enabled || !collider.gameObject.activeInHierarchy)
                {
                    requiresDiscovery = true;
                    return true;
                }
                if (collider.GetShapeHash() != s_ShapeHashes[i] ||
                    collider.transform.localToWorldMatrix != s_Matrices[i])
                    return true;
            }
            return false;
        }

        private static void Rebuild()
        {
            var shapeCount = 0;
            var vertexCount = 0;
            for (var i = 0; i < s_Colliders.Count; i++)
            {
                var collider = s_Colliders[i];
                if (!collider || !collider.enabled || collider.shapeCount == 0 || !collider.gameObject.activeInHierarchy)
                    continue;

                s_PhysicsShapeGroup.Clear();
                collider.GetShapes(s_PhysicsShapeGroup);
                var localToWorld = s_PhysicsShapeGroup.localToWorldMatrix;
                var radiusScale = Mathf.Max(localToWorld.MultiplyVector(Vector3.right).magnitude,
                    localToWorld.MultiplyVector(Vector3.up).magnitude);
                s_ShapeHashes[i] = collider.GetShapeHash();
                s_Matrices[i] = collider.transform.localToWorldMatrix;
                EnsureCapacity(shapeCount + s_PhysicsShapeGroup.shapeCount,
                    vertexCount + s_PhysicsShapeGroup.vertexCount);

                for (var shapeIndex = 0; shapeIndex < s_PhysicsShapeGroup.shapeCount; shapeIndex++)
                {
                    var physicsShape = s_PhysicsShapeGroup.GetShape(shapeIndex);
                    var shape = new Spawner.CollisionShapeData
                    {
                        Type = ConvertShapeType(physicsShape.shapeType),
                        VertexStart = vertexCount,
                        VertexCount = physicsShape.vertexCount,
                        Radius = physicsShape.radius * radiusScale
                    };
                    for (var vertexIndex = 0; vertexIndex < physicsShape.vertexCount; vertexIndex++)
                    {
                        s_Vertices[vertexCount++] = s_PhysicsShapeGroup.GetShapeVertex(shapeIndex, vertexIndex);
                    }
                    shape.LocalToWorld = localToWorld;
                    s_Shapes[shapeCount++] = shape;
                }
            }
            s_ShapeCount = shapeCount;
            s_SnapshotHandle = new BuildWorldSpaceSnapshotJob
            {
                Shapes = s_Shapes,
                Vertices = s_Vertices
            }.Schedule(shapeCount, 1);
            s_Dirty = false;
        }

        private static Spawner.CollisionShapeType ConvertShapeType(PhysicsShapeType2D type) => type switch
        {
            PhysicsShapeType2D.Circle => Spawner.CollisionShapeType.Circle,
            PhysicsShapeType2D.Capsule => Spawner.CollisionShapeType.Capsule,
            PhysicsShapeType2D.Edges => Spawner.CollisionShapeType.Edges,
            _ => Spawner.CollisionShapeType.Polygon
        };

        private static void EnsureCapacity(int requiredShapes, int requiredVertices)
        {
            if (requiredShapes > s_Shapes.Length) Resize(ref s_Shapes, Mathf.NextPowerOfTwo(requiredShapes));
            if (requiredVertices > s_Vertices.Length) Resize(ref s_Vertices, Mathf.NextPowerOfTwo(requiredVertices));
        }

        private static int GetCentralCollisionMask()
        {
            // Collision-enabled spawners intentionally share these flags. Choosing one mask lets
            // the Burst loop consume a pre-filtered shape list with no per-shape layer branch.
            foreach (var spawner in s_Spawners)
            {
                if (spawner != null && spawner.isActiveAndEnabled && spawner.EnableCollisions)
                    return spawner.CollisionMaskValue;
            }
            return 0;
        }

        private static void Resize<T>(ref NativeArray<T> array, int capacity) where T : struct
        {
            var replacement = new NativeArray<T>(capacity, Allocator.Persistent);
            NativeArray<T>.Copy(array, replacement, array.Length);
            array.Dispose();
            array = replacement;
        }

        [BurstCompile(OptimizeFor = OptimizeFor.Performance, FloatMode = FloatMode.Fast, FloatPrecision = FloatPrecision.Low)]
        private struct BuildWorldSpaceSnapshotJob : IJobParallelFor
        {
            public NativeArray<Spawner.CollisionShapeData> Shapes;
            [NativeDisableParallelForRestriction]
            public NativeArray<Vector2> Vertices;

            public void Execute(int index)
            {
                var shape = Shapes[index];
                var boundsMin = new Vector2(float.MaxValue, float.MaxValue);
                var boundsMax = new Vector2(float.MinValue, float.MinValue);
                for (var vertexIndex = 0; vertexIndex < shape.VertexCount; vertexIndex++)
                {
                    var offset = shape.VertexStart + vertexIndex;
                    var worldVertex = (Vector2)shape.LocalToWorld.MultiplyPoint3x4(Vertices[offset]);
                    Vertices[offset] = worldVertex;
                    boundsMin = Vector2.Min(boundsMin, worldVertex);
                    boundsMax = Vector2.Max(boundsMax, worldVertex);
                }

                var radiusExtents = Vector2.one * shape.Radius;
                shape.BoundsMin = boundsMin - radiusExtents;
                shape.BoundsMax = boundsMax + radiusExtents;
                Shapes[index] = shape;
            }
        }
    }
}
