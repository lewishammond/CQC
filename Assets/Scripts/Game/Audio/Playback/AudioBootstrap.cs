using UnityEngine;

namespace CQC.Game.Audio
{
    /// <summary>
    /// Makes sure every run (menus, a level played straight from the Editor, builds) has
    /// exactly one <see cref="SplitScreenAudioSystem"/> + <see cref="SoundPlayer"/>, kept
    /// across scene loads. A scene that already has its own system is left alone.
    /// </summary>
    internal static class AudioBootstrap
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Create()
        {
            if (SplitScreenAudioSystem.Instance != null)
            {
                if (SplitScreenAudioSystem.Instance.GetComponent<SoundPlayer>() == null)
                    SplitScreenAudioSystem.Instance.gameObject.AddComponent<SoundPlayer>();
                return;
            }

            var audio = new GameObject("Audio");
            Object.DontDestroyOnLoad(audio);
            audio.AddComponent<AudioListener>();
            audio.AddComponent<SplitScreenAudioSystem>();
            audio.AddComponent<SoundPlayer>();
        }
    }
}
