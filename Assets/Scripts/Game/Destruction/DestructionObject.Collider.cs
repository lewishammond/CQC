using CQC.Game.Physics;
using Unity.U2D.Physics;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject
    {
        [SerializeField] private PhysicsArea targetArea;

        private OutlineArea runtimeDestructionArea;

        private void ApplyColliderPaths()
        {
            OutlineArea destructionArea = GetOrCreateDestructionArea();
            bool wasEnabled = destructionArea.enabled;
            destructionArea.SetPaths(colliderVertices, colliderPathRanges);

            if (targetArea != null && targetArea != destructionArea)
                targetArea.enabled = false;

            destructionArea.enabled = colliderPathRanges.Length > 0;
            if (wasEnabled && destructionArea.enabled)
                destructionArea.ApplyGeometry();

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
