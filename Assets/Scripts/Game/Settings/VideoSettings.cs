using System.Collections.Generic;
using CQC.Settings;
using CQC.Game.Localization;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace CQC.Game.Settings
{
    /// <summary>
    /// Applies the Video settings: window mode, resolution, monitor, VSync, frame cap, render scale and MSAA, and the
    /// post-processing levels (bloom, brightness, heavy effects) on every scene <see cref="Volume"/>. Owns the quality
    /// preset: picking a preset sets the detail values, and changing a detail by hand turns the preset to Custom.
    /// Particle and debris density are applied by the particle sim and fracture systems themselves.
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class VideoSettings
    {
        public const string ResolutionProvider = "video.resolution";
        public const string MonitorProvider = "video.monitor";

        /// <summary>The detail values each preset stands for (Custom keeps whatever the player set).</summary>
        private readonly struct Preset
        {
            public Preset(float renderScale, float particles, float debris, bool heavy, int msaa)
            {
                RenderScale = renderScale;
                Particles = particles;
                Debris = debris;
                Heavy = heavy;
                Msaa = msaa;
            }

            public readonly float RenderScale, Particles, Debris;
            public readonly bool Heavy;
            public readonly int Msaa;
        }

        [NoAutoStaticsCleanup]
        private static readonly Preset[] s_Presets = {
            new(0.75f, 0.5f, 0.4f, false, 1), // Low
            new(1f, 0.75f, 0.7f, false, 1),   // Medium
            new(1f, 1f, 1f, true, 2),         // High
            new(1f, 1f, 1f, true, 4),         // Ultra
        };

        private static readonly Dictionary<VolumeProfile, (float bloom, float exposure, bool exposureSet)> s_Base = new();
        private static readonly List<DisplayInfo> s_Displays = new();
        private static QualityPresetSetting? s_LastPreset;
        private static string s_AppliedDisplay;
        private static float s_OriginalRenderScale = -1f;
        private static int s_OriginalMsaa;
        private static GameSettings s_Settings;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Init()
        {
            SettingOptionProviders.Register(ResolutionProvider, FillResolutions);
            SettingOptionProviders.Register(MonitorProvider, FillMonitors);
            SceneManager.sceneLoaded -= OnSceneLoaded;
            SceneManager.sceneLoaded += OnSceneLoaded;
            Application.quitting -= RestoreRenderAsset;
            Application.quitting += RestoreRenderAsset;
            GameSettingsHub.Unsubscribe(Apply);
            GameSettingsHub.Subscribe(Apply);
        }

        private static void Apply(GameSettings settings)
        {
            if (NormalisePreset(settings)) {
                // Re-announce so every system sees the preset's detail values, not the half-edited ones.
                GameSettingsHub.Apply(settings);
                return;
            }
            s_Settings = settings;
            ApplyDisplay(settings);
            QualitySettings.vSyncCount = settings.VSync ? 1 : 0;
            Application.targetFrameRate = settings.FrameCap >= 240 ? -1 : Mathf.Max(30, settings.FrameCap);
            ApplyRenderAsset(settings);
            ApplyVolumes(settings);
            FpsCounter.SetVisible(settings.ShowFps);
        }

        /// <summary>Returns true if it changed any value.</summary>
        private static bool NormalisePreset(GameSettings s)
        {
            var preset = s.QualityPreset;
            bool presetPicked = s_LastPreset.HasValue && s_LastPreset.Value != preset;
            s_LastPreset = preset;
            if (preset == QualityPresetSetting.Custom || (int)preset >= s_Presets.Length)
                return false;
            var p = s_Presets[(int)preset];
            bool matches = Mathf.Approximately(s.RenderScale, p.RenderScale) && Mathf.Approximately(s.ParticleDensity, p.Particles)
                && Mathf.Approximately(s.DebrisDensity, p.Debris) && s.SmoothBloom == p.Heavy
                && s.ChromaticAberration == p.Heavy && s.FilmGrain == p.Heavy && s.LensDistortion == p.Heavy;
            if (matches)
                return false;
            if (presetPicked) {
                s.RenderScale = p.RenderScale;
                s.ParticleDensity = p.Particles;
                s.DebrisDensity = p.Debris;
                s.SmoothBloom = p.Heavy;
                s.ChromaticAberration = p.Heavy;
                s.FilmGrain = p.Heavy;
                s.LensDistortion = p.Heavy;
            } else {
                s.QualityPreset = QualityPresetSetting.Custom;
                s_LastPreset = QualityPresetSetting.Custom;
            }
            return true;
        }

        // ---------------------------------------------------------------- Display

        private static void ApplyDisplay(GameSettings s)
        {
            // The Editor's Game view ignores these; only builds have a real window.
            if (Application.isEditor || Application.isMobilePlatform || Application.isConsolePlatform)
                return;
            var mode = s.DisplayMode switch {
                DisplayModeSetting.Fullscreen => FullScreenMode.ExclusiveFullScreen,
                DisplayModeSetting.Windowed => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow,
            };
            string key = s.DisplayMode + "|" + s.Resolution + "|" + s.Monitor;
            if (key == s_AppliedDisplay)
                return;
            bool monitorChanged = s_AppliedDisplay == null || !s_AppliedDisplay.EndsWith("|" + s.Monitor);
            s_AppliedDisplay = key;

            if (monitorChanged && !string.IsNullOrEmpty(s.Monitor)) {
                Screen.GetDisplayLayout(s_Displays);
                foreach (var display in s_Displays)
                    if (display.name == s.Monitor) {
                        Screen.MoveMainWindowTo(display, Vector2Int.zero);
                        break;
                    }
            }
            var native = Screen.mainWindowDisplayInfo;
            int width = native.width, height = native.height;
            if (TryParseResolution(s.Resolution, out int w, out int h)) {
                width = w;
                height = h;
            }
            Screen.SetResolution(width, height, mode);
        }

        private static bool TryParseResolution(string value, out int width, out int height)
        {
            width = height = 0;
            if (string.IsNullOrEmpty(value))
                return false;
            int x = value.IndexOf('x');
            return x > 0 && int.TryParse(value.Substring(0, x), out width) && int.TryParse(value.Substring(x + 1), out height);
        }

        private static void FillResolutions(List<SettingOption> into)
        {
            into.Add(new SettingOption("", TextTables.Ui("Settings.Resolution.Native")));
            var seen = new HashSet<string>();
            var all = Screen.resolutions;
            for (int i = all.Length - 1; i >= 0; i--) {
                string value = all[i].width + "x" + all[i].height;
                if (seen.Add(value))
                    into.Add(new SettingOption(value, all[i].width + " × " + all[i].height));
            }
        }

        private static void FillMonitors(List<SettingOption> into)
        {
            into.Add(new SettingOption("", TextTables.Ui("Settings.Monitor.Primary")));
            Screen.GetDisplayLayout(s_Displays);
            foreach (var display in s_Displays)
                if (!string.IsNullOrEmpty(display.name))
                    into.Add(new SettingOption(display.name, display.name));
        }

        // ---------------------------------------------------------------- Render scale and MSAA

        private static void ApplyRenderAsset(GameSettings s)
        {
            if (GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
                return;
            if (s_OriginalRenderScale < 0f) {
                s_OriginalRenderScale = urp.renderScale;
                s_OriginalMsaa = urp.msaaSampleCount;
            }
            urp.renderScale = Mathf.Clamp(s.RenderScale, 0.5f, 1f);
            int preset = (int)s.QualityPreset;
            if (preset < s_Presets.Length)
                urp.msaaSampleCount = s_Presets[preset].Msaa;
        }

        // The URP asset is a project asset: put it back so play mode doesn't leave it edited.
        private static void RestoreRenderAsset()
        {
            if (s_OriginalRenderScale < 0f || GraphicsSettings.currentRenderPipeline is not UniversalRenderPipelineAsset urp)
                return;
            urp.renderScale = s_OriginalRenderScale;
            urp.msaaSampleCount = s_OriginalMsaa;
        }

        // ---------------------------------------------------------------- Post-processing

        private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
        {
            if (s_Settings != null)
                ApplyVolumes(s_Settings);
        }

        // Works on each volume's own runtime copy of its profile, scaled from the authored values in the shared asset.
        private static void ApplyVolumes(GameSettings s)
        {
            var volumes = Object.FindObjectsByType<Volume>(FindObjectsInactive.Include);
            foreach (var volume in volumes) {
                var shared = volume.sharedProfile;
                if (shared == null)
                    continue;
                if (!s_Base.TryGetValue(shared, out var authored)) {
                    shared.TryGet(out Bloom bloomAsset);
                    shared.TryGet(out ColorAdjustments colourAsset);
                    authored = (bloomAsset != null ? bloomAsset.intensity.value : 0f,
                        colourAsset != null && colourAsset.postExposure.overrideState ? colourAsset.postExposure.value : 0f,
                        colourAsset != null && colourAsset.postExposure.overrideState);
                    s_Base[shared] = authored;
                }
                var profile = volume.profile; // instantiates the volume's own copy on first use
                if (profile.TryGet(out Bloom bloom)) {
                    bloom.intensity.value = authored.bloom * Mathf.Max(0f, s.BloomIntensity);
                    bloom.highQualityFiltering.value = s.SmoothBloom;
                }
                if (!profile.TryGet(out ColorAdjustments colour))
                    colour = profile.Add<ColorAdjustments>();
                colour.postExposure.overrideState = authored.exposureSet || !Mathf.Approximately(s.Brightness, 1f);
                colour.postExposure.value = authored.exposure + Mathf.Log(Mathf.Max(0.05f, s.Brightness), 2f);
                // One toggle per effect the game's profiles use. Panini projection is a lens warp too.
                SetHeavy<ChromaticAberration>(profile, shared, s.ChromaticAberration);
                SetHeavy<FilmGrain>(profile, shared, s.FilmGrain);
                SetHeavy<LensDistortion>(profile, shared, s.LensDistortion);
                SetHeavy<PaniniProjection>(profile, shared, s.LensDistortion);
            }
        }

        private static void SetHeavy<T>(VolumeProfile profile, VolumeProfile shared, bool heavy) where T : VolumeComponent
        {
            if (profile.TryGet(out T component) && shared.TryGet(out T authored))
                component.active = heavy && authored.active;
        }
    }
}
