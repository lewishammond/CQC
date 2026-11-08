using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AddressableAssets;
using UnityEngine.Audio;
using UnityEngine.ResourceManagement.AsyncOperations;
using Random = UnityEngine.Random;

namespace CQC.Game.Audio
{
    /// <summary>
    /// One kind of sound ("ship engine", "bullet hit", "menu move"). Hooks ask the
    /// <see cref="ISoundPlayer"/> to play a cue; the cue decides which clip, how loud,
    /// how it pans across split screens and how many may overlap.
    /// Clips are Addressable references, loaded for every Addressable cue by <see cref="SoundLibrary"/> at startup.
    /// </summary>
    [CreateAssetMenu(menuName = "CQC/Audio/Sound Cue", fileName = "SoundCue")]
    public sealed class SoundCue : ScriptableObject
    {
        [Tooltip("Notes for yourself: when this plays and which hook plays it.")]
        [SerializeField, TextArea(1, 3)] private string notes;

        [Header("What plays")]
        [Tooltip("One is picked at random each time. An Audio Random Container also works as a single entry.")]
        [SerializeField] private AssetReferenceT<AudioResource>[] clipReferences = new AssetReferenceT<AudioResource>[0];

        [SerializeField] private AudioMixerGroup mixerGroup;
        [Tooltip("Keeps playing while the game is paused (pause menu, controller disconnect). Tick for menu sounds.")]
        [SerializeField] private bool playsWhilePaused;

        [Header("How it sounds")]
        [SerializeField, Range(0f, 1f)] private float loudness = 1f;
        [Tooltip("Random change in loudness each play, so repeats don't sound identical.")]
        [SerializeField, Range(0f, 1f)] private float loudnessVariety = 0.1f;
        [SerializeField, Range(0.25f, 3f)] private float pitch = 1f;
        [Tooltip("Random change in pitch each play.")]
        [SerializeField, Range(0f, 0.5f)] private float pitchVariety = 0.05f;
        [Tooltip("Cut the sound short after this many seconds (fading out by the end). 0 = play the whole clip. Not used by loops.")]
        [SerializeField, Min(0f)] private float maxLength;
        [Tooltip("How long the fade-out at Max Length takes (seconds).")]
        [SerializeField, Min(0f)] private float fadeOutTime = 0.5f;

        [Header("Where it is heard")]
        [Tooltip("UI, music, announcer: same loudness for everyone, no split-screen panning.")]
        [SerializeField] private bool heardEverywhere;
        [SerializeField, Min(0f)] private float fullLoudnessDistance = 1f;
        [SerializeField, Min(0.01f)] private float silentDistance = 20f;
        [Tooltip("Loudness from Full Loudness Distance (left) to Silent Distance (right). The default drops fast close up " +
                 "and tails off, like a real sound. Use 'Reset' in the curve's menu to get it back.")]
        [SerializeField] private AnimationCurve fadeWithDistance = SplitScreenAudioEmitter.CreateNaturalFade();
        [Tooltip("How much duller it gets as it fades with distance. 0 = just as bright far away (UI-like), 1 = very muffled.")]
        [SerializeField, Range(0f, 1f)] private float muffleWithDistance = 0.7f;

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
        public bool PlaysWhilePaused => playsWhilePaused;
        public bool HeardEverywhere => heardEverywhere;
        public float FullLoudnessDistance => fullLoudnessDistance;
        public float SilentDistance => silentDistance;
        public AnimationCurve FadeWithDistance => fadeWithDistance;
        public float MuffleWithDistance => muffleWithDistance;
        public int MaxAtOnce => maxAtOnce;
        public float MinGap => minGap;
        public int Importance => importance;
        public float MaxLength => maxLength;
        public float FadeOutTime => fadeOutTime;
        public float Responsiveness => responsiveness;
        public bool HasClips => clipReferences != null && clipReferences.Length > 0;

        // Runtime-only: the loaded clips, stamped with the SoundLibrary session that loaded them so stale data
        // from a previous Play Mode session (domain reload off) is never used.
        [NonSerialized] private AudioResource[] m_Loaded;
        [NonSerialized] private int m_LoadedSession;

        /// <summary>True once every clip is loaded and its audio data is ready to play.</summary>
        public bool IsLoaded => m_Loaded != null && m_LoadedSession == SoundLibrary.Session;

        /// <summary>Loaded and at least one clip actually loaded (a broken reference loads as nothing).</summary>
        public bool HasLoadedClips => IsLoaded && m_Loaded.Length > 0;

        /// <summary>A random loaded clip, or null if the cue isn't loaded yet.</summary>
        public AudioResource PickClip()
        {
            if (!IsLoaded || m_Loaded.Length == 0)
                return null;
            return m_Loaded[m_Loaded.Length == 1 ? 0 : Random.Range(0, m_Loaded.Length)];
        }

        /// <summary>
        /// Loads every clip reference and waits until the audio data is decoded. Handles are added to
        /// <paramref name="handles"/> so the library can keep them alive for the session.
        /// </summary>
        internal async Awaitable LoadClipsAsync(int session, List<AsyncOperationHandle> handles)
        {
            var references = clipReferences ?? Array.Empty<AssetReferenceT<AudioResource>>();
            var pending = new AsyncOperationHandle<AudioResource>[references.Length];
            for (var index = 0; index < references.Length; index++)
            {
                if (references[index] == null || !references[index].RuntimeKeyIsValid())
                {
                    Debug.LogWarning($"[Sound] Cue '{name}' has an empty or invalid clip slot {index}.", this);
                    continue;
                }

                pending[index] = Addressables.LoadAssetAsync<AudioResource>(references[index].RuntimeKey);
                handles.Add(pending[index]);
            }

            var loaded = new List<AudioResource>(references.Length);
            foreach (var handle in pending)
            {
                if (!handle.IsValid())
                    continue;
                while (!handle.IsDone)
                    await Awaitable.NextFrameAsync();
                if (handle.Status != AsyncOperationStatus.Succeeded || handle.Result == null)
                {
                    Debug.LogWarning($"[Sound] Cue '{name}' could not load a clip: {handle.OperationException?.Message}", this);
                    continue;
                }

                if (handle.Result is AudioClip clip)
                    await LoadAudioDataAsync(clip);
                loaded.Add(handle.Result);
            }

            m_Loaded = loaded.ToArray();
            m_LoadedSession = session;
        }

        private async Awaitable LoadAudioDataAsync(AudioClip clip)
        {
            // Streaming clips read from disk while playing; there is nothing to preload.
            if (clip.loadType == AudioClipLoadType.Streaming)
                return;
            if (clip.loadState == AudioDataLoadState.Unloaded)
                clip.LoadAudioData();
            while (clip.loadState == AudioDataLoadState.Loading)
                await Awaitable.NextFrameAsync();
            if (clip.loadState == AudioDataLoadState.Failed)
                Debug.LogWarning($"[Sound] Cue '{name}': audio data for '{clip.name}' failed to load.", this);
        }

        /// <summary>Tests: treat these runtime-made clips as this cue's loaded clips.</summary>
        internal void SetLoadedClipsForTests(params AudioResource[] clips)
        {
            clipReferences = new AssetReferenceT<AudioResource>[clips.Length];
            for (var index = 0; index < clips.Length; index++)
                clipReferences[index] = new AssetReferenceT<AudioResource>(string.Empty);
            m_Loaded = clips;
            m_LoadedSession = SoundLibrary.Session;
        }

#if UNITY_EDITOR
        /// <summary>Editor preview: a random clip straight from the project, loaded or not.</summary>
        public AudioResource PickEditorClip()
        {
            if (!HasClips)
                return null;
            var reference = clipReferences[clipReferences.Length == 1 ? 0 : Random.Range(0, clipReferences.Length)];
            return reference?.editorAsset;
        }
#endif

        public float PickLoudness(float scale) =>
            Mathf.Clamp01(loudness * scale * (1f - Random.Range(0f, loudnessVariety)));

        public float PickPitch(float scale) =>
            pitch * scale * (1f + Random.Range(-pitchVariety, pitchVariety));

        public float LoopLoudness(float input01) => Mathf.Clamp01(loudness * loudnessByInput.Evaluate(Mathf.Clamp01(input01)));
        public float LoopPitch(float input01) => pitch * pitchByInput.Evaluate(Mathf.Clamp01(input01));

        private void OnValidate()
        {
            silentDistance = Mathf.Max(fullLoudnessDistance + 0.01f, silentDistance);
            fadeWithDistance ??= SplitScreenAudioEmitter.CreateNaturalFade();
            loudnessByInput ??= AnimationCurve.Linear(0f, 0.2f, 1f, 1f);
            pitchByInput ??= AnimationCurve.Linear(0f, 0.8f, 1f, 1.2f);
        }
    }
}
