using UnityEngine;

namespace CQC.Game.Ship
{
    /// <summary>
    /// What the AI (and HUD) may ask about any ship mechanic, without knowing what it does.
    /// </summary>
    public interface IShipMechanic
    {
        /// <summary>The button that triggers it.</summary>
        ShipButton Button { get; }
        /// <summary>Short designer-facing name, e.g. "Primary Fire".</summary>
        string DisplayName { get; }
        /// <summary>Whether pressing the button now would do something.</summary>
        bool IsReady { get; }
        /// <summary>0 = ready, 1 = just used; for mechanics without a cooldown always 0.</summary>
        float Cooldown01 { get; }
        /// <summary>How far its effect reaches in world units, or 0 when range doesn't apply.</summary>
        float EffectiveRange { get; }
    }

    /// <summary>
    /// Base for anything a pilot triggers with a button (guns, boost, shields…). Reads its <see cref="ShipButton"/>
    /// from <see cref="ShipControls"/> and calls <see cref="OnPressed"/>, <see cref="OnHeld"/> and
    /// <see cref="OnReleased"/>. Humans and bots press the same button, so a new mechanic works for both.
    /// </summary>
    [DefaultExecutionOrder(ExecutionOrder)]
    public abstract class ShipMechanic : MonoBehaviour, IShipMechanic
    {
        /// <summary>After <see cref="ShipControls"/>, before ordinary components such as weapons.</summary>
        public const int ExecutionOrder = -40;

        [SerializeField] protected ShipControls controls;
        [Tooltip("The ship button that triggers this mechanic.")]
        [SerializeField] protected ShipButton button;

        private bool isHeld;

        public ShipButton Button => button;
        public virtual string DisplayName => GetType().Name;
        public virtual bool IsReady => isActiveAndEnabled;
        public virtual float Cooldown01 => 0f;
        public virtual float EffectiveRange => 0f;
        /// <summary>Whether this mechanic currently considers its button held.</summary>
        protected bool IsButtonHeld => isHeld;

        protected virtual void Reset()
        {
            controls = GetComponentInParent<ShipControls>();
        }

        protected virtual void Awake()
        {
            if (controls == null)
                controls = GetComponentInParent<ShipControls>();
        }

        protected virtual void Update()
        {
            if (controls == null)
                return;

            bool pressed = controls.WasPressed(button);
            bool released = controls.WasReleased(button);
            // A release and a press in one frame: whichever state we were in ends first.
            if (isHeld) {
                if (released)
                    Release();
                if (pressed)
                    Press();
            } else {
                if (pressed)
                    Press();
                if (released && isHeld)
                    Release();
            }

            if (isHeld && controls.IsHeld(button))
                OnHeld();
        }

        protected virtual void OnDisable()
        {
            if (isHeld)
                Release();
        }

        private void Press()
        {
            isHeld = true;
            OnPressed();
        }

        private void Release()
        {
            isHeld = false;
            OnReleased();
        }

        protected virtual void OnPressed() { }
        /// <summary>Every frame while held, including the frame it was pressed.</summary>
        protected virtual void OnHeld() { }
        protected virtual void OnReleased() { }
    }
}
