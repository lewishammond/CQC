using CQC.Game.Props.Hill;
using UnityEngine;

namespace CQC.Game.AI.Ship.Modes
{
    /// <summary>
    /// Makes a King of the Hill zone a target the AI can pick (a utility's For Each target) and fly to. Hills are public
    /// knowledge, so pilots read them live without seeing them. Added on demand by <see cref="HillIntel"/>.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("")]
    public sealed class HillObjective : MonoBehaviour, IPublicTrackable
    {
        /// <summary>The hill this stands for.</summary>
        public HillZone Hill { get; private set; }

        public bool IsTrackable => this != null && isActiveAndEnabled && Hill != null && Hill.State != HillZoneState.Inactive;
        public Vector2 Position => transform.position;
        public Vector2 Velocity => Vector2.zero;
        public float HeadingDegrees => 0f;
        public float AngularVelocity => 0f;

        /// <summary>The hill's scoring radius in metres.</summary>
        public float Radius => Hill != null ? Hill.Radius : 0f;

        internal void Bind(HillZone hill) => Hill = hill;
    }
}
