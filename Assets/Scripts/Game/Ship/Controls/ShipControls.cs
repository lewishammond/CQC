using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// The ship's control panel: once a frame it asks its <see cref="IShipControlSource"/> (player input, bot, script)
    /// for a <see cref="ShipControlFrame"/>, and works out which buttons went down or up. Flight and every
    /// <see cref="ShipMechanic"/> read from here, so humans and bots drive exactly the same mechanics.
    /// </summary>
    [DefaultExecutionOrder(ExecutionOrder)]
    public sealed class ShipControls : MonoBehaviour
    {
        /// <summary>Runs before mechanics (<see cref="ShipMechanic.ExecutionOrder"/>) so they see this frame's presses.</summary>
        public const int ExecutionOrder = -50;

        [Tooltip("Where controls come from at start. Must implement IShipControlSource (e.g. PlayerShipControlSource).")]
        [SerializeField] private MonoBehaviour initialSource;

        private IShipControlSource source;
        private ShipControlFrame frame;
        private uint pressed;
        private uint released;
        private uint previousHeld;

        public IShipControlSource Source => source;
        /// <summary>The latest frame. Move/Aim feed flight in FixedUpdate; buttons drive mechanics.</summary>
        public ShipControlFrame Frame => frame;
        public Vector2 Move => frame.Move;
        public Vector2 Aim => frame.Aim;

        public bool IsHeld(ShipButton button) => (frame.Held & button.Mask) != 0;
        /// <summary>Whether <paramref name="button"/> went down this frame (including a tap that also ended).</summary>
        public bool WasPressed(ShipButton button) => (pressed & button.Mask) != 0;
        /// <summary>Whether <paramref name="button"/> went up this frame (including the end of a tap).</summary>
        public bool WasReleased(ShipButton button) => (released & button.Mask) != 0;
        /// <summary>Whether <paramref name="button"/> was held last frame, before this frame's presses and releases.</summary>
        public bool WasHeldBefore(ShipButton button) => (previousHeld & button.Mask) != 0;

        private void Awake()
        {
            if (source == null && initialSource != null)
                source = initialSource as IShipControlSource;
        }

        /// <summary>Hands the ship to another pilot. Held buttons are released on the next sample.</summary>
        public void SetSource(IShipControlSource newSource)
        {
            source = newSource;
        }

        private void Update()
        {
            Sample();
        }

        private void OnDisable()
        {
            // Let go of everything: mechanics see the releases if they are still running.
            released = frame.Held;
            pressed = 0;
            previousHeld = frame.Held;
            frame = default;
        }

        private void Sample()
        {
            previousHeld = frame.Held;
            frame = default;
            if (source != null && (source is not Behaviour behaviour || (behaviour != null && behaviour.isActiveAndEnabled)))
                source.Sample(ref frame);

            pressed = (frame.Held & ~previousHeld) | frame.Pressed;
            released = (previousHeld & ~frame.Held) | frame.Released;
        }

        private void OnValidate()
        {
            if (initialSource != null && initialSource is not IShipControlSource) {
                Debug.LogWarning($"{initialSource.GetType().Name} is not an IShipControlSource.", this);
                initialSource = null;
            }
        }
    }
}
