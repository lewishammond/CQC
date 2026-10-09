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
