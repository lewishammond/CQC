using CQC.Game.Menu.BotSetup;
using CQC.Game.Menu.GameModeSelect;
using CQC.Game.Menu.PlayerJoin.NameSelection;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for menu controls that raise their own events: value steppers (bot setup, rules dialog) and
    /// the callsign letter selector. Lives on the GlobalAudio prefab; the controls are created at runtime,
    /// so it listens to their static "any" events. The basic move / confirm / back sounds are in MenuAudio.
    /// </summary>
    public sealed class ControlAudio : MonoBehaviour
    {
        [Tooltip("A value stepper steps left or right (bot setup, rules). Pitch is lower stepping left.")]
        [SerializeField] private SoundCue step;
        [Tooltip("The callsign cursor moves to another letter.")]
        [SerializeField] private SoundCue callsignCursor;
        [Tooltip("A callsign letter changes. It rolls quickly, so set a Min Gap on the cue.")]
        [SerializeField] private SoundCue callsignLetter;

        private void OnEnable()
        {
            BotSetupStepper.AnyStepped += OnStepped;
            RuleRowStepper.AnyStepped += OnStepped;
            ValueClickStepper.AnyStepped += OnStepped;
            CallsignLetterSelector.AnyCursorMoved += OnCursor;
            CallsignLetterSelector.AnyLetterChanged += OnLetter;
        }

        private void OnDisable()
        {
            BotSetupStepper.AnyStepped -= OnStepped;
            RuleRowStepper.AnyStepped -= OnStepped;
            ValueClickStepper.AnyStepped -= OnStepped;
            CallsignLetterSelector.AnyCursorMoved -= OnCursor;
            CallsignLetterSelector.AnyLetterChanged -= OnLetter;
        }

        private void OnStepped(int direction) =>
            Sound.Player.Play(step, Vector2.zero, this, 1f, direction < 0 ? 0.9f : 1.1f);

        private void OnCursor() => Sound.Player.Play(callsignCursor, Vector2.zero, this);
        private void OnLetter() => Sound.Player.Play(callsignLetter, Vector2.zero, this);
    }
}
