using UnityEngine;

namespace CQC.Game.Ship.Playtest
{
    /// <summary>Dev-only: a plain follow camera for the movement harness, with a little velocity look-ahead.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class ShipPlaytestCamera : MonoBehaviour
    {
        [SerializeField] private ShipMovement target;
        [SerializeField, Min(0f)] private float followSharpness = 10f;
        [SerializeField, Min(0f)] private float lookAhead = 0.15f;

        private void LateUpdate()
        {
            if (target == null)
                return;

            Vector3 goal = target.transform.position;
            if (target.Body.isValid)
                goal += (Vector3)(target.Body.linearVelocity * lookAhead);
            goal.z = transform.position.z;

            float blend = 1f - Mathf.Exp(-followSharpness * Time.unscaledDeltaTime);
            transform.position = Vector3.Lerp(transform.position, goal, blend);
        }
    }
}
