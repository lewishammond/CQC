using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        [SerializeField] private PhysicsArea targetArea;

        [Tooltip("Rebuilding the physics shapes is the expensive part of a hit, so a chipped object rebuilds at most " +
                 "once every this many fixed steps; holes made in between merge into one rebuild. 0 = every hit. " +
                 "Severing always rebuilds straight away.")]
        [SerializeField, Min(0)] private int colliderRebuildIntervalSteps = 3;

        private OutlineArea runtimeDestructionArea;
        private bool colliderGeometryDirty;
        private bool colliderHasPaths;
        private int nextColliderRebuildStep;

        // Copies the finished job paths into the area now (cheap); the shape rebuild waits for the interval.
        private void ApplyColliderPaths(bool immediate)
        {
            OutlineArea destructionArea = GetOrCreateDestructionArea();
            destructionArea.SetPaths(colliderVertices, colliderPathRanges);
            colliderHasPaths = colliderPathRanges.Length > 0;

            if (targetArea != null && targetArea != destructionArea)
                targetArea.enabled = false;

            colliderGeometryDirty = true;
            if (immediate || DestructionObjectTicker.FixedStep >= nextColliderRebuildStep)
                RebuildColliderGeometry();
        }

        /// <summary>Rebuilds a deferred collider once its interval has passed. Returns whether one is still waiting.</summary>
        internal bool TickDeferredCollider()
        {
            if (!colliderGeometryDirty)
                return false;

            if (DestructionObjectTicker.FixedStep < nextColliderRebuildStep)
                return true;

            RebuildColliderGeometry();
            return false;
        }

        private void RebuildColliderGeometry()
        {
            colliderGeometryDirty = false;
            nextColliderRebuildStep = DestructionObjectTicker.FixedStep + colliderRebuildIntervalSteps;

            OutlineArea destructionArea = GetOrCreateDestructionArea();
            using (s_ColliderMarker.Auto())
            {
                bool wasEnabled = destructionArea.enabled;
                destructionArea.enabled = colliderHasPaths;
                if (wasEnabled && destructionArea.enabled)
                    destructionArea.ApplyGeometry();
            }

            // Let baked solid-space users (AI navigation) know this obstacle changed shape.
            CQC.Game.Physics.ObstacleChanges.Raise(new Bounds(transform.position, transform.lossyScale * 2f));
        }

        private bool IsOwnArea(PhysicsArea area)
        {
            return area != null && (area == targetArea || area == runtimeDestructionArea);
        }

        private void RouteContactCallbacks(PhysicsArea area)
        {
            if (area == null || area.callbackTarget != null)
                return;

            area.callbackSource = PhysicsArea.CallbackSourceType.Area;
            area.callbackTarget = this;
            area.ApplyDefinition();
        }

        private OutlineArea GetOrCreateDestructionArea()
        {
            if (runtimeDestructionArea != null)
                return runtimeDestructionArea;

            runtimeDestructionArea = targetArea as OutlineArea;
            if (runtimeDestructionArea != null)
                return runtimeDestructionArea;

            runtimeDestructionArea = gameObject.AddComponent<OutlineArea>();

            if (targetArea == null)
            {
                runtimeDestructionArea.definition = PhysicsDefaults2D.ShapeDefinition;
                RouteContactCallbacks(runtimeDestructionArea);
                return runtimeDestructionArea;
            }

            runtimeDestructionArea.definition = targetArea.definition;
            runtimeDestructionArea.definitionAsset = targetArea.definitionAsset;
            runtimeDestructionArea.contactAsset = targetArea.contactAsset;
            runtimeDestructionArea.materialAsset = targetArea.materialAsset;
            runtimeDestructionArea.transformation = targetArea.transformation;
            runtimeDestructionArea.callbackSource = targetArea.callbackSource;
            runtimeDestructionArea.callbackTarget = targetArea.callbackTarget;
            return runtimeDestructionArea;
        }
    }
}
