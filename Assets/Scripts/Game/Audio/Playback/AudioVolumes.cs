using CQC.Settings;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Audio;

namespace CQC.Game.Audio
{
    /// <summary>The player-facing volume sliders. Each one drives an exposed parameter on the GameMixer.</summary>
    public enum VolumeChannel
    {
        Master,
        Music,
        Sfx,
        Ui,
        Announcer,
        Ambience,
    }

    /// <summary>
    /// Player volume settings (0-1 per channel): applies them to the mixer, and follows them through
    /// <see cref="GameSettingsHub"/>. Call <see cref="Set"/> from a slider and <see cref="Save"/> when the player
    /// lets go. Values set before the mixer is known are applied as soon as the first sound plays.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class AudioVolumes
    {
        private static readonly string[] s_Parameters = { "MasterVolume", "MusicVolume", "SfxVolume", "UiVolume", "AnnouncerVolume", "AmbienceVolume" };
        private static readonly float[] s_Linear = { 1f, 1f, 1f, 1f, 1f, 1f };
        private static readonly float[] s_Authored = new float[6];
        private static AudioMixer s_Mixer;
        private static bool s_Night;
        private static bool s_MuteUnfocused = true;
        private static float s_AuthoredThreshold, s_AuthoredMakeup;

        // Night output: the master compressor (exposed as NightThreshold / NightMakeup) bites much earlier and the
        // make-up gain brings quiet sounds up.
        private const float k_NightThreshold = -24f;
        private const float k_NightMakeup = 9f;

        public static float Get(VolumeChannel channel) => s_Linear[(int)channel];

        /// <summary>Sets a channel to 0-1 and applies it right away.</summary>
        public static void Set(VolumeChannel channel, float linear01)
        {
            s_Linear[(int)channel] = Mathf.Clamp01(linear01);
            Push((int)channel);
        }

        /// <summary>Writes the current settings (volumes included) to the player's settings file.</summary>
        public static void Save()
        {
            if (!GameSettingsHub.IsLoaded)
                return;
            var settings = GameSettingsHub.Current;
            settings.MasterVolume = s_Linear[(int)VolumeChannel.Master];
            settings.MusicVolume = s_Linear[(int)VolumeChannel.Music];
            settings.SfxVolume = s_Linear[(int)VolumeChannel.Sfx];
            settings.UiVolume = s_Linear[(int)VolumeChannel.Ui];
            settings.AnnouncerVolume = s_Linear[(int)VolumeChannel.Announcer];
            settings.AmbienceVolume = s_Linear[(int)VolumeChannel.Ambience];
            _ = GameSettingsHub.SaveAsync();
        }

        /// <summary>Follows the shared settings from startup: applies volumes on load and on every change.</summary>
        internal static void LoadSaved()
        {
            Application.focusChanged -= OnFocusChanged;
            Application.focusChanged += OnFocusChanged;
            GameSettingsHub.Unsubscribe(ApplySettings);
            GameSettingsHub.Subscribe(ApplySettings);
        }

        private static void ApplySettings(GameSettings settings)
        {
            s_Linear[(int)VolumeChannel.Master] = Mathf.Clamp01(settings.MasterVolume);
            s_Linear[(int)VolumeChannel.Music] = Mathf.Clamp01(settings.MusicVolume);
            s_Linear[(int)VolumeChannel.Sfx] = Mathf.Clamp01(settings.SfxVolume);
            s_Linear[(int)VolumeChannel.Ui] = Mathf.Clamp01(settings.UiVolume);
            s_Linear[(int)VolumeChannel.Announcer] = Mathf.Clamp01(settings.AnnouncerVolume);
            s_Linear[(int)VolumeChannel.Ambience] = Mathf.Clamp01(settings.AmbienceVolume);
            s_Night = settings.AudioOutput == AudioOutputSetting.Night;
            s_MuteUnfocused = settings.MuteWhenUnfocused;
            PushAll();
            OnFocusChanged(Application.isFocused);
        }

        // Mute when unfocused (Audio tab): the listener goes silent while the window is in the background.
        private static void OnFocusChanged(bool focused) =>
            AudioListener.volume = focused || !s_MuteUnfocused || Application.isEditor ? 1f : 0f;

        /// <summary>Called when a cue with a mixer group plays, so the mixer is known without a scene reference.</summary>
        internal static void Register(AudioMixer mixer)
        {
            if (mixer == null || s_Mixer == mixer)
                return;
            s_Mixer = mixer;
            // Read the balanced values authored in the mixer; player volumes are applied on top of them.
            for (var i = 0; i < s_Parameters.Length; i++)
            {
                s_Mixer.ClearFloat(s_Parameters[i]);
                s_Authored[i] = s_Mixer.GetFloat(s_Parameters[i], out var db) ? db : 0f;
            }
            s_Mixer.ClearFloat("NightThreshold");
            s_Mixer.ClearFloat("NightMakeup");
            s_AuthoredThreshold = s_Mixer.GetFloat("NightThreshold", out var threshold) ? threshold : 0f;
            s_AuthoredMakeup = s_Mixer.GetFloat("NightMakeup", out var makeup) ? makeup : 0f;
            PushAll();
        }

        private static void PushAll()
        {
            for (var i = 0; i < s_Linear.Length; i++)
                Push(i);
            if (s_Mixer == null)
                return;
            s_Mixer.SetFloat("NightThreshold", s_Night ? Mathf.Min(s_AuthoredThreshold, k_NightThreshold) : s_AuthoredThreshold);
            s_Mixer.SetFloat("NightMakeup", s_Night ? s_AuthoredMakeup + k_NightMakeup : s_AuthoredMakeup);
        }

        private static void Push(int index)
        {
            if (s_Mixer == null)
                return;
            var linear = s_Linear[index];
            var offsetDb = linear <= 0.0001f ? -80f : Mathf.Log10(linear) * 20f;
            s_Mixer.SetFloat(s_Parameters[index], linear <= 0.0001f ? -80f : Mathf.Max(-80f, s_Authored[index] + offsetDb));
        }
    }
}
