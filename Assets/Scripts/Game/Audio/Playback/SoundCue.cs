using UnityEngine;
using UnityEngine.Audio;

namespace CQC.Game.Audio
{
    /// <summary>
    /// One kind of sound ("ship engine", "bullet hit", "menu move"). Hooks ask the
    /// <see cref="ISoundPlayer"/> to play a cue; the cue decides which clip, how loud,
    /// how it pans across split screens and how many may overlap.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/Audio/Sound Cue", fileName = "SoundCue")]
    public sealed class SoundCue : ScriptableObject
    {
        [Header("What plays")]
        [Tooltip("One is picked at random each time. An Audio Random Container also works as a single entry.")]
        [SerializeField] private AudioResource[] clips = new AudioResource[0];
        [SerializeField] private AudioMixerGroup mixerGroup;

        [Header("How it sounds")]
        [SerializeField, Range(0f, 1f)] private float loudness = 1f;
        [Tooltip("Random change in loudness each play, so repeats don't sound identical.")]
        [SerializeField, Range(0f, 1f)] private float loudnessVariety = 0.1f;
        [SerializeField, Range(0.25f, 3f)] private float pitch = 1f;
        [Tooltip("Random change in pitch each play.")]
        [SerializeField, Range(0f, 0.5f)] private float pitchVariety = 0.05f;

        [Header("Where it is heard")]
        [Tooltip("UI, music, announcer: same loudness for everyone, no split-screen panning.")]
        [SerializeField] private bool heardEverywhere;
        [SerializeField, Min(0f)] private float fullLoudnessDistance = 1f;
        [SerializeField, Min(0.01f)] private float silentDistance = 20f;
        [SerializeField, Min(0.01f)] private float stereoWidth = 10f;
        [SerializeField] private AnimationCurve fadeWithDistance = AnimationCurve.Linear(0f, 1f, 1f, 0f);

        [Header("Crowd control")]
        [Tooltip("Most copies of this cue playing at once. The oldest is cut when full.")]
        [SerializeField, Min(1)] private int maxAtOnce = 4;
        [Tooltip("Ignore a new play if the last one started less than this long ago (seconds).")]
        [SerializeField, Min(0f)] private float minGap;
        [Tooltip("Higher wins when the game runs out of voices.")]
        [SerializeField, Range(0, 255)] private int importance = 128;

        [Header("Loops (engines, hums)")]
        [Tooltip("Loudness against the loop's 0-1 input (e.g. throttle).")]
        [SerializeField] private AnimationCurve loudnessByInput = AnimationCurve.Linear(0f, 0.2f, 1f, 1f);
        [Tooltip("Pitch multiplier against the loop's 0-1 input.")]
        [SerializeField] private AnimationCurve pitchByInput = AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f);
        [Tooltip("How quickly the loop follows its input (per second). Higher is snappier.")]
        [SerializeField, Min(0.01f)] private float responsiveness = 8f;

        public AudioMixerGroup MixerGroup => mixerGroup;
        public bool HeardEverywhere => heardEverywhere;
        public float FullLoudnessDistance => fullLoudnessDistance;
        public float SilentDistance => silentDistance;
        public float StereoWidth => stereoWidth;
        public AnimationCurve FadeWithDistance => fadeWithDistance;
        public int MaxAtOnce => maxAtOnce;
        public float MinGap => minGap;
        public int Importance => importance;
        public float Responsiveness => responsiveness;
        public bool HasClips => clips != null && clips.Length > 0;

        public AudioResource PickClip()
        {
            if (!HasClips)
                return null;
            return clips[clips.Length == 1 ? 0 : Random.Range(0, clips.Length)];
        }

        public float PickLoudness(float scale) =>
            Mathf.Clamp01(loudness * scale * (1f - Random.Range(0f, loudnessVariety)));

        public float PickPitch(float scale) =>
            pitch * scale * (1f + Random.Range(-pitchVariety, pitchVariety));

        public float LoopLoudness(float input01) => Mathf.Clamp01(loudness * loudnessByInput.Evaluate(Mathf.Clamp01(input01)));
        public float LoopPitch(float input01) => pitch * pitchByInput.Evaluate(Mathf.Clamp01(input01));

        private void OnValidate()
        {
            silentDistance = Mathf.Max(fullLoudnessDistance + 0.01f, silentDistance);
            fadeWithDistance ??= AnimationCurve.Linear(0f, 1f, 1f, 0f);
            loudnessByInput ??= AnimationCurve.Linear(0f, 0.2f, 1f, 1f);
            pitchByInput ??= AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f);
        }
    }
}
