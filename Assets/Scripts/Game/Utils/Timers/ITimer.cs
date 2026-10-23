using System;

namespace CQC.Game.Utils.Timers
{
    /// <summary>
    /// A countdown the caller drives by passing elapsed time to <see cref="Advance"/>. It has no engine dependency, so
    /// it works for scaled, unscaled or fixed time alike.
    /// </summary>
    public interface ITimer
    {
        /// <summary>Raised once per expiry, after the timer's state has been updated.</summary>
        event Action<ITimer> Done;

        /// <summary>Length of one cycle, in the caller's time units.</summary>
        float Duration { get; }

        /// <summary>Time left in the current cycle. Zero or below means the cycle has ended.</summary>
        float Remaining { get; }

        /// <summary>Time elapsed in the current cycle.</summary>
        float Elapsed { get; }

        /// <summary>0 at the start of a cycle, 1 at the end.</summary>
        float Progress { get; }

        /// <summary>True while time is being counted. False when paused, stopped or finished.</summary>
        bool IsRunning { get; }

        /// <summary>
        /// When true, the timer starts a new cycle on expiry and carries any overshoot into it, raising <see cref="Done"/>
        /// once per cycle. When false, the timer stops at zero.
        /// </summary>
        bool Repeating { get; set; }

        /// <summary>True when <see cref="Remaining"/> is zero or below. A timer that has never been started is done.</summary>
        bool IsDone();

        /// <summary>Sets a new <see cref="Duration"/> and starts a cycle from the beginning.</summary>
        void Start(float duration);

        /// <summary>Starts a cycle from the beginning with the current <see cref="Duration"/>.</summary>
        void Start();

        /// <summary>Stops counting without losing the time already elapsed.</summary>
        void Pause();

        /// <summary>Continues counting from where <see cref="Pause"/> left off.</summary>
        void Resume();

        /// <summary>Stops counting and rewinds the current cycle to its start.</summary>
        void Reset();

        /// <summary>Counts down by <paramref name="deltaTime"/>. Does nothing while paused or done.</summary>
        void Advance(float deltaTime);
    }
}
