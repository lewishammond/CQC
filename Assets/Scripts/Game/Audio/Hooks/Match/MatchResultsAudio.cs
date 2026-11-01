using CQC.Game.UI.MatchResults;
using UnityEngine;

namespace CQC.Game.Audio.Hooks
{
    /// <summary>
    /// Sounds for the results screen reveal. Lives on the GlobalAudio prefab and finds the screen when it
    /// appears. Every cue should be "Heard Everywhere".
    /// </summary>
    public sealed class MatchResultsAudio : MonoBehaviour
    {
        [Tooltip("A result row slides in.")]
        [SerializeField] private SoundCue row;
        [Tooltip("Each step of the drumroll before the winner.")]
        [SerializeField] private SoundCue drumrollStep;
        [Tooltip("The winner is revealed.")]
        [SerializeField] private SoundCue climax;
        [Tooltip("Playlist points land on the standings.")]
        [SerializeField] private SoundCue points;
        [Tooltip("A row overtakes another in the standings.")]
        [SerializeField] private SoundCue placeChange;

        private ObjectWatcher<MatchResultsScreen> m_Screen;

        private void Awake() => m_Screen = new ObjectWatcher<MatchResultsScreen>(
            screen => screen.Beat += OnBeat, screen => screen.Beat -= OnBeat);

        private void OnDisable() => m_Screen.Release();
        private void Update() => m_Screen.Tick();

        private void OnBeat(MatchResultsBeat beat)
        {
            var cue = beat switch
            {
                MatchResultsBeat.Row => row,
                MatchResultsBeat.DrumrollStep => drumrollStep,
                MatchResultsBeat.Climax => climax,
                MatchResultsBeat.Points => points,
                MatchResultsBeat.PlaceChange => placeChange,
                _ => null,
            };
            Sound.Player.Play(cue, Vector2.zero, this);
        }
    }
}
