using CQC.Game.Props.CTF;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Makes a flag or a flag base a target the AI can pick (a utility's For Each target) and fly to. Flags and bases
    /// are public knowledge, so pilots read them live without seeing them. Added on demand by <see cref="CtfIntel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class FlagObjective : MonoBehaviour, IPublicTrackable
    {
        private Vector2 m_LastPosition;
        private Vector2 m_Velocity;

        /// <summary>The flag, when this is a flag; null for a base.</summary>
        public FlagState Flag { get; private set; }

        /// <summary>The base, when this is a base; null for a flag.</summary>
        public FlagBase Base { get; private set; }

        public bool IsTrackable => this != null && isActiveAndEnabled;
        public Vector2 Position => transform.position;
        public Vector2 Velocity => m_Velocity;
        public float HeadingDegrees => transform.eulerAngles.z;
        public float AngularVelocity => 0f;

        internal void Bind(FlagState flag, FlagBase flagBase)
        {
            Flag = flag;
            Base = flagBase;
            m_LastPosition = Position;
            m_Velocity = Vector2.zero;
        }

        private void FixedUpdate()
        {
            float dt = Time.fixedDeltaTime;
            Vector2 position = Position;
            if (dt > 0f)
                m_Velocity = (position - m_LastPosition) / dt;
            m_LastPosition = position;
        }
    }
}
