using CQC.Game.Ship;
using UnityEngine;

namespace CQC.Game.AI.Samples
{
    /// <summary>
    /// A target dummy's "pilot": flies a slow figure-eight and never shoots. Shows the simplest possible
    /// <see cref="IShipControlSource"/>: anything that fills in a control frame can fly a ship, the same way players
    /// and bots do.
    /// </summary>
    public sealed class SampleScriptedControlSource : MonoBehaviour, IShipControlSource
    {
        [Tooltip("Seconds for one full figure-eight.")]
        [SerializeField, Min(1f)] private float loopTime = 12f;
        [Tooltip("How hard to thrust (0..1).")]
        [SerializeField, Range(0f, 1f)] private float throttle = 0.5f;

        private float phase;

        private void OnEnable() => phase = Random.value * Mathf.PI * 2f;

        public void Sample(ref ShipControlFrame frame)
        {
            float t = phase + Time.time * Mathf.PI * 2f / loopTime;
            // Derivative of a lemniscate-ish curve (sin t, sin 2t / 2): the direction to fly along a figure-eight.
            var direction = new Vector2(Mathf.Cos(t), Mathf.Cos(2f * t)).normalized;
            frame.Move = direction * throttle;
            frame.Aim = direction;
        }
    }
}
