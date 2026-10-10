using UnityEngine;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>Dev-only: a camera locked rigidly onto the ship for the movement harness, so it never trails behind.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ShipPlaytestCamera : MonoBehaviour
    {
        [SerializeField] private ShipMovement target;
        [Tooltip("Seconds of velocity to lead the ship by. 0 = dead centre.")]
        [SerializeField, Min(0f)] private float lookAhead;

        private void OnEnable()
        {
            // Outside a match nothing assigns ships to cameras, so claim the target's speed lines here.
            var speedLines = target != null ? target.GetComponentInChildren<ShipSpeedLines>(true) : null;
            if (speedLines != null)
                speedLines.SetOwnerCamera(GetComponent<Camera>());
        }

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector3 goal = target.transform.position;
            if (lookAhead > 0f && target.Body.isValid)
                goal += (Vector3)(target.Body.linearVelocity * lookAhead);
            goal.z = transform.position.z;
            transform.position = goal;
        }
    }
}
