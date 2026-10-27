#if UNITY_EDITOR
using Unity.Scripting.LifecycleManagement;
using UnityEditor;
using UnityEngine;

namespace CQC.Game.Arena
{
    public partial class ArenaBounds
    {
        // Scene debug overlay; not player-facing, so not palette-bound.
        [NoAutoStaticsCleanup] private static readonly Color GizmoEdge = new(1f, 0.35f, 0.3f, 1f);
        [NoAutoStaticsCleanup] private static readonly Color GizmoBackground = new(1f, 1f, 1f, 0.35f);

        // Transforms can't change inside OnValidate, so resize the background just after it.
        private void OnValidate()
        {
            EditorApplication.delayCall -= ApplyAfterValidate;
            EditorApplication.delayCall += ApplyAfterValidate;
        }

        private void ApplyAfterValidate()
        {
            if (this != null && isActiveAndEnabled)
                ApplyToBackground();
        }

        partial void RecordUndo(Transform target)
        {
            if (!Application.isPlaying)
                Undo.RecordObject(target, "Fit Background To Arena");
        }

        private void OnDrawGizmos()
        {
            Vector3 center = transform.position;
            Handles.color = GizmoEdge;
            Handles.DrawWireDisc(center, Vector3.forward, radius, 3f);
            Handles.Label(center + Vector3.up * radius, $"Arena r={radius:0.#} ({selfDestructSeconds:0.#}s)");

            Handles.color = GizmoBackground;
            float half = radius * BackgroundExtent;
            Vector3 a = center + new Vector3(-half, -half), b = center + new Vector3(half, -half);
            Vector3 c = center + new Vector3(half, half), d = center + new Vector3(-half, half);
            Handles.DrawDottedLines(new[] { a, b, b, c, c, d, d, a }, 6f);
        }
    }
}
#endif
