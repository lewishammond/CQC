using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// Makes any plain object trackable from its Transform (test dummies, turrets, props), with no physics body. Velocity
    /// and spin are measured from how the Transform moved last frame. Nose along +Y, like ships.
    /// </summary>
    public sealed class TransformTrackable : MonoBehaviour, ITrackable
    {
        private Vector2 m_LastPosition;
        private float m_LastHeading;
        private Vector2 m_Velocity;
        private float m_AngularVelocity;

        public bool IsTrackable => this != null && isActiveAndEnabled;

        public Vector2 Position => transform.position;

        public Vector2 Velocity => m_Velocity;

        public float HeadingDegrees => transform.eulerAngles.z;

        public float AngularVelocity => m_AngularVelocity;

        private void OnEnable()
        {
            m_LastPosition = Position;
            m_LastHeading = HeadingDegrees;
            m_Velocity = Vector2.zero;
            m_AngularVelocity = 0f;
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f)
                return;

            Vector2 position = Position;
            float heading = HeadingDegrees;
            m_Velocity = (position - m_LastPosition) / dt;
            m_AngularVelocity = Mathf.DeltaAngle(m_LastHeading, heading) / dt;
            m_LastPosition = position;
            m_LastHeading = heading;
        }
    }
}
