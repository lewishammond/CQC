using System.Collections.Generic;
using CQC.Game.Lifecycle;
using UnityEngine;

namespace CQC.Game.Destruction
{
    public partial class DestructionObject : IRespawnable
    {
        private readonly List<Vector2> intactOutlineVertices = new();
        private readonly List<Vector2Int> intactOutlineRanges = new();
        private Sprite intactSprite;

        // The authored sprite and outline, so a respawn can undo every hole.
        private void CacheIntactState()
        {
            intactSprite = spriteRenderer != null ? spriteRenderer.sprite : null;
            if (targetArea is OutlineArea outline)
                outline.GetPaths(intactOutlineVertices, intactOutlineRanges);
        }

        /// <summary>Undoes all damage: the original sprite and collider come back and pending hits are dropped.</summary>
        public void RestoreIntact()
        {
            CompleteAndDisposeDestructionJobs();

            if (spriteRenderer != null && intactSprite != null)
                spriteRenderer.sprite = intactSprite;
            DestroyRuntimeAssets();

            if (runtimeDestructionArea != null)
            {
                if (runtimeDestructionArea == targetArea)
                    runtimeDestructionArea.SetPaths(intactOutlineVertices, intactOutlineRanges);
                else
                {
                    runtimeDestructionArea.ClearPaths();
                    runtimeDestructionArea.enabled = false;
                }
            }

            if (targetArea != null)
            {
                bool wasEnabled = targetArea.enabled;
                targetArea.enabled = true;
                if (wasEnabled)
                    targetArea.ApplyGeometry();
            }
        }

        void IRespawnable.OnDied()
        {
        }

        void IRespawnable.OnRespawned() => RestoreIntact();
    }
}
