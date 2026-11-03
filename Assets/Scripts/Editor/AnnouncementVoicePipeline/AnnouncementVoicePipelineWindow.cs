using Unity.Scripting.LifecycleManagement;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;
using UnityEditor;
using UnityEditor.AddressableAssets;
using UnityEditor.AddressableAssets.Settings;
using UnityEngine;
using Debug = UnityEngine.Debug;

/// <summary>
/// A local, deterministic announcement-audio batch tool. It deliberately has no speech generation,
/// voice conversion, cloud service, or network dependency. The optional transcription step only asks
/// a user-configured local whisper.cpp executable for text used to suggest an asset name.
/// </summary>
[NoAutoStaticsCleanup] // Reflection handles resolved once from UnityEditor.AudioUtil.
public sealed class AnnouncementVoicePipelineWindow : EditorWindow
{
    private const string DefaultRawFolder = "Assets/Audio/AnnouncementPipeline/Raw";
    private const string DefaultOutputFolder = "Assets/Audio/AnnouncementPipeline/Staging";
    private const string LegacyOutputFolder = "Assets/Audio/Announcements/Processed";
    private const string DefaultAnnouncementLibraryFolder = "Assets/Audio/Announcements";
    private const string RandomRecordingsFolderName = "Random Recordings";
    private const string SettingsAssetPath = "Assets/Settings/AnnouncementVoicePipelineSettings.asset";
    private const string ProjectWhisperExecutablePath = "Library/AnnouncementVoiceTools/whisper-cli.exe";
    private const string ProjectWhisperModelPath = "Library/AnnouncementVoiceTools/ggml-base.en.bin";
    private const int RecordingSampleRate = 48000;
    private const float MinimumUsefulRecordingPeak = 0.001f;

    [Serializable]
    private sealed class VoiceLine
    {
        public bool selected = true;
        public string sourceAssetPath;
        public string transcript;
        public string identifier;
        public int takeNumber;
        public bool useTranscribedTitle = true;
        public string lastOutputAssetPath;
        // -1 means "use the end of the source clip". Keeping this per take makes trimming
        // intentional and avoids silently removing words after a short pause.
        public float trimStartSeconds;
        public float trimEndSeconds = -1f;
    }

    private readonly List<VoiceLine> lines = new();
    private Vector2 windowScrollPosition;
    private bool showToolPaths;
    private bool showRecording = true;
    private bool showFilterSettings;
    private bool showAudacityRecipe;
    private string ffmpegPath;
    private string whisperPath;
    private string whisperModelPath;
    private string outputFolder;
    private string rawFolder;
    private string announcementLibraryFolder;
    private bool robotVoiceEnabled;
    private float robotPitchHz;
    private float robotFormantShift;
    private float robotMetalAmount;
    private float pitchSemitones;
    private float highPassHz;
    private float lowPassHz;
    private float compressorThresholdDb;
    private float compressorRatio;
    private float tremoloHz;
    private float tremoloDepth;
    private float syntheticCarrierHz;
    private float syntheticCarrierDepth;
    private float bitCrusherMix;
    private int bitCrusherBits;
    private int bitCrusherSamples;
    private float spectralShiftHz;
    private float paReflectionMs;
    private float paReflectionGain;
    private float outputGainDb;
    private string recordingDevice;
    private string recordingIdentifier;
    private int recordingTake;
    private int recordingMaxSeconds;
    private AudioClip activeMicrophoneClip;
    private Process ffmpegRecordingProcess;
    private string ffmpegRecordingAssetPath;
    private string ffmpegRecordingIdentifier;
    private int ffmpegRecordingTake;
    private bool isRecording;
    private double recordingStartTime;
    private float liveRecordingPeak;
    private int lastMicrophonePosition;
    private AnnouncementVoicePipelineSettings settings;
    private bool noiseSuppressionEnabled;
    private float noiseReductionDb;
    private float deEssAmount;
    private float deEssFocus;
    private bool trimSilenceEnabled;
    private float silenceThresholdDb;
    private int silencePaddingMs;
    private int silenceEndDurationMs;
    private float lowMidBodyGainDb;
    private bool addConvertedToAddressables;
    private string addressablesGroupName;
    private AnnouncementVoicePipelinePreset selectedPreset;

    private string RandomContainersFolder => announcementLibraryFolder + "/Random Audio Containers";

    private static readonly Type AudioUtilType = typeof(AudioImporter).Assembly.GetType("UnityEditor.AudioUtil");
    private static readonly MethodInfo PlayPreviewClipMethod = AudioUtilType?.GetMethod(
        "PlayPreviewClip",
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic,
        null,
        new[] { typeof(AudioClip), typeof(int), typeof(bool) },
        null);
    private static readonly MethodInfo StopAllPreviewClipsMethod = AudioUtilType?.GetMethod(
        "StopAllPreviewClips",
        BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic);

    [MenuItem("CQC/Windows/Announcement Voice Pipeline", priority = 531)]
    private static void Open()
    {
        var window = GetWindow<AnnouncementVoicePipelineWindow>("Announcement Voice Pipeline");
        window.minSize = new Vector2(680f, 520f);
    }

    private void OnEnable()
    {
        minSize = new Vector2(680f, 520f);
        settings = LoadOrCreateSettings();
        LoadSettings();
        EditorApplication.update += UpdateRecording;
    }

    private void OnDisable()
    {
        SaveSettings();
        StopMicrophoneRecording(false);
        StopPreview();
        EditorApplication.update -= UpdateRecording;
    }

    private void OnGUI()
    {
        EditorGUI.BeginChangeCheck();
        windowScrollPosition = EditorGUILayout.BeginScrollView(windowScrollPosition, GUILayout.ExpandHeight(true));
        EditorGUILayout.Space(6);
        EditorGUILayout.LabelField("Local Announcement Voice Pipeline", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox(
            "A transparent, local DSP workflow for human recordings. It does not generate a voice, clone a voice, " +
            "or send audio to a service. Workflow: 1. Record a take, 2. Preview the processed result, 3. Done moves it into the announcement library. " +
            "Random Audio Containers are only made when you explicitly press Create containers.", MessageType.Info);

        DrawPresetControls();
        DrawToolPaths();
        DrawRecordingFlow();
        DrawFilterSettings();
        DrawBatchToolbar();
        DrawLines();
        DrawAudacityRecipe();
        EditorGUILayout.EndScrollView();

        if (EditorGUI.EndChangeCheck())
        {
            SaveSettings();
        }
    }

    private void DrawToolPaths()
    {
        showToolPaths = EditorGUILayout.Foldout(showToolPaths, "Local tools and output", true);
        if (!showToolPaths)
        {
            return;
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("FFmpeg runs the fixed filter chain and writes 48 kHz mono WAV files.", EditorStyles.wordWrappedMiniLabel);
            DrawPathField("FFmpeg executable", ref ffmpegPath, "Locate FFmpeg", "exe");
            DrawPathField("whisper.cpp executable (optional)", ref whisperPath, "Locate whisper-cli", "exe");
            DrawPathField("whisper.cpp model (optional)", ref whisperModelPath, "Locate model", "bin");

            using (new EditorGUILayout.HorizontalScope())
            {
                rawFolder = EditorGUILayout.TextField("Raw recordings folder", rawFolder);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                outputFolder = EditorGUILayout.TextField("Output folder", outputFolder);
                if (GUILayout.Button("Choose", GUILayout.Width(62)))
                {
                    var absoluteFolder = EditorUtility.OpenFolderPanel("Processed audio output folder", Application.dataPath, string.Empty);
                    if (!string.IsNullOrEmpty(absoluteFolder))
                    {
                        var assetPath = ToAssetPath(absoluteFolder);
                        if (assetPath == null)
                        {
                            EditorUtility.DisplayDialog("Folder must be in Assets", "Choose a folder inside this Unity project's Assets directory.", "OK");
                        }
                        else
                        {
                            outputFolder = assetPath;
                        }
                    }
                }
            }

            announcementLibraryFolder = EditorGUILayout.TextField("Published clips folder", announcementLibraryFolder);

            EditorGUILayout.LabelField("Transcription is optional. Set both whisper.cpp paths to turn it on; it is used only to prefill text and an export ID.", EditorStyles.wordWrappedMiniLabel);
            addConvertedToAddressables = EditorGUILayout.Toggle("Add converted clips to Addressables", addConvertedToAddressables);
            using (new EditorGUI.DisabledScope(!addConvertedToAddressables))
            {
                addressablesGroupName = EditorGUILayout.TextField("Addressables group", addressablesGroupName);
            }

            EditorGUILayout.LabelField("Converted clips are imported as mono Vorbis, decompressed on load, and preloaded for immediate in-game announcements.", EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void DrawPresetControls()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Pipeline preset", EditorStyles.boldLabel);
            selectedPreset = (AnnouncementVoicePipelinePreset)EditorGUILayout.ObjectField("Preset asset", selectedPreset, typeof(AnnouncementVoicePipelinePreset), false);
            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Create preset asset"))
                {
                    CreatePresetAsset();
                }

                using (new EditorGUI.DisabledScope(selectedPreset == null))
                {
                    if (GUILayout.Button("Apply preset"))
                    {
                        CopyPresetToWindow(selectedPreset);
                    }

                    if (GUILayout.Button("Save window to preset"))
                    {
                        CopyWindowToPreset(selectedPreset);
                    }
                }
            }

            EditorGUILayout.LabelField("Preset assets include tool paths, all folders, the Addressables group, recording defaults, and every cleanup/effect setting.", EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void CreatePresetAsset()
    {
        var assetPath = EditorUtility.SaveFilePanelInProject("Create announcement voice preset", "Announcement Voice Preset", "asset", "Choose where to save the reusable pipeline preset.", "Assets/Settings");
        if (string.IsNullOrWhiteSpace(assetPath))
        {
            return;
        }

        var preset = CreateInstance<AnnouncementVoicePipelinePreset>();
        CopyWindowToPreset(preset);
        AssetDatabase.CreateAsset(preset, assetPath);
        AssetDatabase.SaveAssets();
        selectedPreset = preset;
        Selection.activeObject = preset;
        ShowNotification(new GUIContent("Created announcement voice preset."));
    }

    private void CopyPresetToWindow(AnnouncementVoicePipelinePreset preset)
    {
        if (preset == null)
        {
            return;
        }

        ffmpegPath = preset.ffmpegPath;
        whisperPath = preset.whisperPath;
        whisperModelPath = preset.whisperModelPath;
        rawFolder = preset.rawFolder;
        outputFolder = preset.outputFolder;
        announcementLibraryFolder = preset.announcementLibraryFolder;
        addConvertedToAddressables = preset.addConvertedToAddressables;
        addressablesGroupName = preset.addressablesGroupName;
        recordingDevice = preset.recordingDevice;
        recordingIdentifier = preset.recordingIdentifier;
        recordingTake = preset.recordingTake;
        recordingMaxSeconds = preset.recordingMaxSeconds;
        noiseSuppressionEnabled = preset.noiseSuppressionEnabled;
        noiseReductionDb = preset.noiseReductionDb;
        deEssAmount = preset.deEssAmount;
        deEssFocus = preset.deEssFocus;
        trimSilenceEnabled = preset.trimSilenceEnabled;
        silenceThresholdDb = preset.silenceThresholdDb;
        silencePaddingMs = preset.silencePaddingMs;
        silenceEndDurationMs = preset.silenceEndDurationMs;
        robotVoiceEnabled = preset.robotVoiceEnabled;
        robotPitchHz = preset.robotPitchHz;
        robotFormantShift = preset.robotFormantShift;
        robotMetalAmount = preset.robotMetalAmount;
        pitchSemitones = preset.pitchSemitones;
        highPassHz = preset.highPassHz;
        lowPassHz = preset.lowPassHz;
        lowMidBodyGainDb = preset.lowMidBodyGainDb;
        compressorThresholdDb = preset.compressorThresholdDb;
        compressorRatio = preset.compressorRatio;
        tremoloHz = preset.tremoloHz;
        tremoloDepth = preset.tremoloDepth;
        syntheticCarrierHz = preset.syntheticCarrierHz;
        syntheticCarrierDepth = preset.syntheticCarrierDepth;
        bitCrusherMix = preset.bitCrusherMix;
        bitCrusherBits = preset.bitCrusherBits;
        bitCrusherSamples = preset.bitCrusherSamples;
        spectralShiftHz = preset.spectralShiftHz;
        paReflectionMs = preset.paReflectionMs;
        paReflectionGain = preset.paReflectionGain;
        outputGainDb = preset.outputGainDb;
        SaveSettings();
        ShowNotification(new GUIContent("Applied announcement voice preset."));
    }

    private void CopyWindowToPreset(AnnouncementVoicePipelinePreset preset)
    {
        if (preset == null)
        {
            return;
        }

        preset.ffmpegPath = ffmpegPath;
        preset.whisperPath = whisperPath;
        preset.whisperModelPath = whisperModelPath;
        preset.rawFolder = rawFolder;
        preset.outputFolder = outputFolder;
        preset.announcementLibraryFolder = announcementLibraryFolder;
        preset.addConvertedToAddressables = addConvertedToAddressables;
        preset.addressablesGroupName = addressablesGroupName;
        preset.recordingDevice = recordingDevice;
        preset.recordingIdentifier = recordingIdentifier;
        preset.recordingTake = recordingTake;
        preset.recordingMaxSeconds = recordingMaxSeconds;
        preset.noiseSuppressionEnabled = noiseSuppressionEnabled;
        preset.noiseReductionDb = noiseReductionDb;
        preset.deEssAmount = deEssAmount;
        preset.deEssFocus = deEssFocus;
        preset.trimSilenceEnabled = trimSilenceEnabled;
        preset.silenceThresholdDb = silenceThresholdDb;
        preset.silencePaddingMs = silencePaddingMs;
        preset.silenceEndDurationMs = silenceEndDurationMs;
        preset.robotVoiceEnabled = robotVoiceEnabled;
        preset.robotPitchHz = robotPitchHz;
        preset.robotFormantShift = robotFormantShift;
        preset.robotMetalAmount = robotMetalAmount;
        preset.pitchSemitones = pitchSemitones;
        preset.highPassHz = highPassHz;
        preset.lowPassHz = lowPassHz;
        preset.lowMidBodyGainDb = lowMidBodyGainDb;
        preset.compressorThresholdDb = compressorThresholdDb;
        preset.compressorRatio = compressorRatio;
        preset.tremoloHz = tremoloHz;
        preset.tremoloDepth = tremoloDepth;
        preset.syntheticCarrierHz = syntheticCarrierHz;
        preset.syntheticCarrierDepth = syntheticCarrierDepth;
        preset.bitCrusherMix = bitCrusherMix;
        preset.bitCrusherBits = bitCrusherBits;
        preset.bitCrusherSamples = bitCrusherSamples;
        preset.spectralShiftHz = spectralShiftHz;
        preset.paReflectionMs = paReflectionMs;
        preset.paReflectionGain = paReflectionGain;
        preset.outputGainDb = outputGainDb;
        EditorUtility.SetDirty(preset);
        if (AssetDatabase.Contains(preset))
        {
            AssetDatabase.SaveAssetIfDirty(preset);
        }
        SaveSettings();
        ShowNotification(new GUIContent("Saved window settings to preset."));
    }

    private void DrawRecordingFlow()
    {
        showRecording = EditorGUILayout.Foldout(showRecording, "1. Record from microphone", true);
        if (!showRecording)
        {
            return;
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            if (HasActiveDraft())
            {
                EditorGUILayout.HelpBox("A draft is already active. Preview it, press Done to publish it, or Trash draft to discard it before recording another line.", MessageType.Info);
                return;
            }

            var devices = Microphone.devices;
            if (devices == null || devices.Length == 0)
            {
                EditorGUILayout.HelpBox("Unity cannot see a recording microphone. Connect/select a microphone in Windows, then reopen this window.", MessageType.Warning);
                return;
            }

            var deviceIndex = Array.IndexOf(devices, recordingDevice);
            if (deviceIndex < 0)
            {
                deviceIndex = 0;
                recordingDevice = devices[0];
            }

            using (new EditorGUI.DisabledScope(isRecording))
            {
                deviceIndex = EditorGUILayout.Popup("Microphone", deviceIndex, devices);
                recordingDevice = devices[deviceIndex];
                recordingIdentifier = EditorGUILayout.TextField("Line ID", recordingIdentifier);
                recordingTake = FindNextTake(MakeIdentifier(recordingIdentifier));
                EditorGUILayout.LabelField("Next take (automatic)", recordingTake.ToString());
                recordingMaxSeconds = Mathf.Clamp(EditorGUILayout.IntSlider("Maximum seconds", recordingMaxSeconds, 2, 30), 2, 30);
            }

            using (new EditorGUILayout.HorizontalScope())
            {
                if (isRecording)
                {
                    var elapsed = GetRecordingDurationSeconds();
                    EditorGUILayout.LabelField($"Recording  {elapsed:0.0}s / {recordingMaxSeconds}s", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(
                        ffmpegRecordingProcess != null ? "Capture backend: FFmpeg DirectShow" : "Input level: " + FormatInputLevel(liveRecordingPeak),
                        EditorStyles.miniLabel);
                    if (GUILayout.Button("Stop, save & transcribe", GUILayout.Height(26)))
                    {
                        StopMicrophoneRecording(true);
                    }
                }
                else
                {
                    if (GUILayout.Button("Record from selected microphone", GUILayout.Height(26)))
                    {
                        StartMicrophoneRecording();
                    }

                    if (GUILayout.Button("Add WAV instead", GUILayout.Height(26), GUILayout.Width(120)))
                    {
                        AddRecordings();
                    }
                }
            }

            EditorGUILayout.LabelField("Record saves a raw take and optionally transcribes it locally. Preview applies the deterministic announcer filter without publishing it. Done publishes the previewed take.", EditorStyles.wordWrappedMiniLabel);
        }
    }

    private void DrawFilterSettings()
    {
        showFilterSettings = EditorGUILayout.Foldout(showFilterSettings, "Tweakable deterministic filters", true);
        if (!showFilterSettings)
        {
            return;
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Arena PA announcer", EditorStyles.boldLabel);
            noiseSuppressionEnabled = EditorGUILayout.Toggle(new GUIContent("Noise suppression", "Deterministic FFT denoising before the voice effects."), noiseSuppressionEnabled);
            using (new EditorGUI.DisabledScope(!noiseSuppressionEnabled))
            {
                noiseReductionDb = EditorGUILayout.Slider("Noise reduction", noiseReductionDb, 0f, 30f);
            }

            deEssAmount = EditorGUILayout.Slider(new GUIContent("De-ess amount", "Reduces harsh s, sh, and ch sounds before the synthetic effects. Zero bypasses it."), deEssAmount, 0f, 1f);
            using (new EditorGUI.DisabledScope(deEssAmount < 0.001f))
            {
                deEssFocus = EditorGUILayout.Slider(new GUIContent("Sibilance focus", "Adjusts which high-frequency consonants receive the reduction."), deEssFocus, 0f, 1f);
            }

            EditorGUILayout.LabelField("Each take has its own manual Keep range below. The processor never removes silence automatically.", EditorStyles.wordWrappedMiniLabel);

            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Robot voice", EditorStyles.boldLabel);
            robotVoiceEnabled = EditorGUILayout.Toggle(new GUIContent("Robotise", "Replaces the speaker's own pitch with a steady mechanical drone, so it no longer sounds like a pitched human voice."), robotVoiceEnabled);
            using (new EditorGUI.DisabledScope(!robotVoiceEnabled))
            {
                robotPitchHz = EditorGUILayout.Slider(new GUIContent("Robot pitch (Hz)", "Pitch of the drone. Lower is deeper; around 90 Hz is a deep announcer."), robotPitchHz, 60f, 300f);
                robotFormantShift = EditorGUILayout.Slider(new GUIContent("Body size", "Below 1 sounds like a bigger machine, above 1 a smaller one. Moving away from 1 hides the speaker's own voice."), robotFormantShift, 0.75f, 1.35f);
                robotMetalAmount = EditorGUILayout.Slider(new GUIContent("Metal", "Short metallic comb, like a voice inside a chassis."), robotMetalAmount, 0f, 0.95f);
            }

            EditorGUILayout.Space(3);
            pitchSemitones = EditorGUILayout.Slider(new GUIContent("Pitch shift", "Raises or lowers pitch (semitones) while preserving the clip duration."), pitchSemitones, -12f, 12f);
            highPassHz = EditorGUILayout.Slider("High-pass", highPassHz, 40f, 500f);
            lowPassHz = EditorGUILayout.Slider("Low-pass", lowPassHz, 2000f, 12000f);
            lowMidBodyGainDb = EditorGUILayout.Slider(new GUIContent("Low-mid body", "Restores warmth around 250 Hz to avoid an overly nasal PA sound."), lowMidBodyGainDb, 0f, 6f);
            compressorThresholdDb = EditorGUILayout.Slider("Compressor threshold", compressorThresholdDb, -36f, -6f);
            compressorRatio = EditorGUILayout.Slider("Compressor ratio", compressorRatio, 1f, 10f);
            EditorGUILayout.Space(3);
            EditorGUILayout.LabelField("Synthetic character", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("These deterministic texture controls deliberately reduce natural vocal character; they do not generate or clone a voice.", EditorStyles.wordWrappedMiniLabel);
            syntheticCarrierHz = EditorGUILayout.Slider(new GUIContent("Carrier modulation", "Above 20 Hz this acts as ring modulation, adding a synthetic robotic carrier."), syntheticCarrierHz, 20f, 500f);
            syntheticCarrierDepth = EditorGUILayout.Slider("Carrier depth", syntheticCarrierDepth, 0f, 1f);
            bitCrusherMix = EditorGUILayout.Slider(new GUIContent("Bit crusher mix", "Blends in quantization and sample-rate reduction. Set this high to make it obvious."), bitCrusherMix, 0f, 1f);
            bitCrusherBits = EditorGUILayout.IntSlider(new GUIContent("Bit depth", "Lower values sound more stepped and digital."), bitCrusherBits, 1, 16);
            bitCrusherSamples = EditorGUILayout.IntSlider(new GUIContent("Sample hold", "Higher values reduce the effective sample rate and make the crushing much more audible."), bitCrusherSamples, 1, 64);
            spectralShiftHz = EditorGUILayout.Slider(new GUIContent("Alien spectral shift", "Shifts the frequency content itself for a distinctly inhuman timbre without generated audio."), spectralShiftHz, -500f, 500f);

            paReflectionMs = EditorGUILayout.Slider("PA reflection delay", paReflectionMs, 0f, 180f);
            paReflectionGain = EditorGUILayout.Slider("PA reflection gain", paReflectionGain, 0f, 0.6f);
            outputGainDb = EditorGUILayout.Slider("Output gain", outputGainDb, -12f, 12f);

            using (new EditorGUILayout.HorizontalScope())
            {
                if (GUILayout.Button("Copy FFmpeg filter"))
                {
                    EditorGUIUtility.systemCopyBuffer = BuildFilterChain();
                    ShowNotification(new GUIContent("FFmpeg filter copied."));
                }
            }
        }
    }

    private void DrawBatchToolbar()
    {
        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("2. Preview, Save, or Trash", EditorStyles.boldLabel);
        using (new EditorGUILayout.HorizontalScope())
        {
            using (new EditorGUI.DisabledScope(!HasActiveDraft()))
            {
                if (GUILayout.Button("Preview", GUILayout.Height(26)))
                {
                    ConvertSelectedAndPreview();
                }
            }

            using (new EditorGUI.DisabledScope(!HasActiveDraft() || !AssetExists(lines[0].lastOutputAssetPath)))
            {
                if (GUILayout.Button("Save", GUILayout.Height(26)))
                {
                    FinishSelectedLines();
                }
            }

            using (new EditorGUI.DisabledScope(!HasActiveDraft()))
            {
                if (GUILayout.Button("Trash", GUILayout.Height(26)))
                {
                    TrashLine(0);
                }
            }
        }

        using (new EditorGUILayout.HorizontalScope())
        {
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("Reprocess all raw clips", GUILayout.Width(160)))
            {
                ReprocessAllRawClips();
            }

            if (GUILayout.Button("Create containers", GUILayout.Width(150)))
            {
                CreateRandomAudioContainers();
            }
        }

        EditorGUILayout.LabelField("This is a one-draft workflow. Preview writes only to Staging; Save publishes it and clears the draft. Trash discards the raw recording and preview. Reprocess all raw clips replaces existing final WAV contents in place, preserving their GUIDs and Addressables entries. Create containers is the only action that creates or updates Random Audio Containers.", EditorStyles.wordWrappedMiniLabel);
    }

    private void DrawLines()
    {
        if (lines.Count == 0)
        {
            EditorGUILayout.HelpBox("Record a line above or add a WAV, then choose its Keep range and Preview it. Save only after you like the result; otherwise press Trash.", MessageType.None);
            return;
        }

        const int index = 0;
        var line = lines[index];

            using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
            {
                using (new EditorGUILayout.HorizontalScope())
                {
                    EditorGUILayout.LabelField("Current draft", EditorStyles.boldLabel);
                    EditorGUILayout.LabelField(string.IsNullOrEmpty(line.sourceAssetPath) ? "No WAV assigned" : Path.GetFileName(line.sourceAssetPath), EditorStyles.miniLabel);
                    GUILayout.FlexibleSpace();
                }

                var currentSource = string.IsNullOrEmpty(line.sourceAssetPath) ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(line.sourceAssetPath);
                var assignedSource = (AudioClip)EditorGUILayout.ObjectField("Source WAV", currentSource, typeof(AudioClip), false);
                if (assignedSource != currentSource)
                {
                    line.sourceAssetPath = assignedSource == null ? string.Empty : AssetDatabase.GetAssetPath(assignedSource);
                    line.trimStartSeconds = 0f;
                    line.trimEndSeconds = -1f;
                }

                DrawManualTrimRange(line, assignedSource);

                line.transcript = EditorGUILayout.TextField("Transcript", line.transcript);
                using (new EditorGUILayout.HorizontalScope())
                {
                    line.identifier = EditorGUILayout.TextField("Line ID", line.identifier);
                    line.takeNumber = Mathf.Max(0, EditorGUILayout.IntField("Take", line.takeNumber, GUILayout.Width(170)));
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    var nextTake = FindNextTake(line.identifier, line);
                    var otherTakes = GetUsedTakes(line.identifier, line).OrderBy(take => take).ToArray();
                    var usedLabel = otherTakes.Length == 0 ? "No other takes" : "Other takes: " + string.Join(", ", otherTakes);
                    EditorGUILayout.LabelField($"{usedLabel}   ·   Next free: {nextTake}", EditorStyles.miniLabel);
                    if (GUILayout.Button("Use next", GUILayout.Width(70)))
                    {
                        line.takeNumber = nextTake;
                    }
                }

                if (GetUsedTakes(line.identifier, line).Contains(line.takeNumber))
                {
                    EditorGUILayout.HelpBox("This Line ID + Take already exists. Press Use next to keep this take separate, or leave it to intentionally replace the existing published take when you press Save.", MessageType.Warning);
                }

                using (new EditorGUILayout.HorizontalScope())
                {
                    line.useTranscribedTitle = EditorGUILayout.ToggleLeft("Use automatic transcribed title", line.useTranscribedTitle);
                    using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(line.transcript)))
                    {
                        if (GUILayout.Button("Apply transcript", GUILayout.Width(112)))
                        {
                            ApplyTranscriptToLine(line);
                        }
                    }
                }

                EditorGUILayout.LabelField("Preview", BuildOutputAssetPath(line), EditorStyles.miniLabel);
                var finalPath = GetFinalClipAssetPath(MakeIdentifier(line.identifier), line.takeNumber);
                EditorGUILayout.LabelField("Save target", string.IsNullOrEmpty(finalPath) ? "New published take" : "Replaces " + finalPath, EditorStyles.miniLabel);
                using (new EditorGUILayout.HorizontalScope())
                {
                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(line.sourceAssetPath)))
                    {
                        if (GUILayout.Button("Play raw", GUILayout.Width(68)))
                        {
                            PreviewAsset(line.sourceAssetPath);
                        }
                    }

                    using (new EditorGUI.DisabledScope(string.IsNullOrEmpty(line.lastOutputAssetPath)))
                    {
                        if (GUILayout.Button("Play preview", GUILayout.Width(86)))
                        {
                            PreviewAsset(line.lastOutputAssetPath);
                        }

                        if (GUILayout.Button("Select", GUILayout.Width(58)))
                        {
                            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AudioClip>(line.lastOutputAssetPath);
                        }
                    }
                }
            }
    }

    private static void DrawManualTrimRange(VoiceLine line, AudioClip source)
    {
        if (source == null || source.length <= 0f)
        {
            return;
        }

        var start = Mathf.Clamp(line.trimStartSeconds, 0f, source.length);
        var end = line.trimEndSeconds < 0f ? source.length : Mathf.Clamp(line.trimEndSeconds, 0f, source.length);
        if (end <= start)
        {
            end = Mathf.Min(source.length, start + 0.01f);
        }

        EditorGUILayout.MinMaxSlider(new GUIContent("Keep range", "Only this range is sent to FFmpeg. Pauses inside the range are preserved."), ref start, ref end, 0f, source.length);
        EditorGUILayout.LabelField($"Keep {start:0.00}s – {end:0.00}s ({end - start:0.00}s)", EditorStyles.miniLabel);
        line.trimStartSeconds = start;
        line.trimEndSeconds = Mathf.Approximately(end, source.length) ? -1f : end;
    }

    private void TrashLine(int index)
    {
        var line = lines[index];
        var assetPaths = new[] { line.sourceAssetPath, line.lastOutputAssetPath }
            .Where(assetPath => !string.IsNullOrWhiteSpace(assetPath) && AssetDatabase.LoadMainAssetAtPath(assetPath) != null)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();
        if (assetPaths.Length == 0)
        {
            lines.RemoveAt(index);
            return;
        }

        var message = "Move this unfinished recording" + (assetPaths.Length > 1 ? " and its preview" : string.Empty) + " to the system trash? This can be restored from the Recycle Bin.";
        if (!EditorUtility.DisplayDialog("Trash announcement draft", message, "Move to trash", "Cancel"))
        {
            return;
        }

        foreach (var assetPath in assetPaths)
        {
            RemoveFromAddressables(assetPath);
            if (!AssetDatabase.MoveAssetToTrash(assetPath))
            {
                Debug.LogWarning("Announcement Voice Pipeline could not move to trash: " + assetPath);
            }
        }

        lines.RemoveAt(index);
        AssetDatabase.Refresh();
        AssetDatabase.SaveAssets();
        GUIUtility.ExitGUI();
    }

    private void DrawAudacityRecipe()
    {
        showAudacityRecipe = EditorGUILayout.Foldout(showAudacityRecipe, "Audacity equivalent (same no-AI workflow)", true);
        if (!showAudacityRecipe)
        {
            return;
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            EditorGUILayout.LabelField("Use this if you want to audition the exact treatment by ear in Audacity before batch-exporting with this tool.", EditorStyles.wordWrappedMiniLabel);
            EditorGUILayout.SelectableLabel(BuildAudacityRecipe(), EditorStyles.wordWrappedLabel, GUILayout.MinHeight(105));
            if (GUILayout.Button("Copy Audacity recipe"))
            {
                EditorGUIUtility.systemCopyBuffer = BuildAudacityRecipe();
                ShowNotification(new GUIContent("Audacity recipe copied."));
            }
        }
    }

    private void AddRecordings()
    {
        var selectedFiles = EditorUtility.OpenFilePanelWithFilters("Add announcement recordings", Application.dataPath, new[] { "WAV recordings", "wav" });
        if (string.IsNullOrEmpty(selectedFiles))
        {
            return;
        }

        AddRecording(selectedFiles);
    }

    private void AddRecording(string absoluteSourcePath)
    {
        if (HasActiveDraft())
        {
            EditorUtility.DisplayDialog("Finish the current draft", "Save or Trash the current draft before adding another WAV.", "OK");
            return;
        }

        var sourceAssetPath = ToAssetPath(absoluteSourcePath);
        if (sourceAssetPath == null)
        {
            EnsureAssetFolder(rawFolder);
            var targetAssetPath = AssetDatabase.GenerateUniqueAssetPath(rawFolder + "/" + Path.GetFileName(absoluteSourcePath));
            File.Copy(absoluteSourcePath, ToAbsolutePath(targetAssetPath));
            AssetDatabase.Refresh();
            sourceAssetPath = targetAssetPath;
        }

        var sourceName = Path.GetFileNameWithoutExtension(sourceAssetPath);
        var identifier = MakeIdentifier(sourceName);
        var takeNumber = FindNextTake(identifier);
        if (TryGetAnnouncementTake(sourceName, out var parsedIdentifier, out var parsedTake))
        {
            identifier = parsedIdentifier;
            takeNumber = GetUsedTakes(identifier).Contains(parsedTake) ? FindNextTake(identifier) : parsedTake;
        }

        SetActiveDraft(new VoiceLine
        {
            sourceAssetPath = sourceAssetPath,
            identifier = identifier,
            takeNumber = takeNumber
        });
    }

    private bool HasActiveDraft()
    {
        return lines.Count > 0;
    }

    private void SetActiveDraft(VoiceLine line)
    {
        lines.Clear();
        line.selected = true;
        lines.Add(line);
    }

    private void StartMicrophoneRecording()
    {
        if (isRecording || HasActiveDraft())
        {
            return;
        }

        try
        {
            StopPreview();
            if (!IsExecutableAvailable(ffmpegPath))
            {
                throw new InvalidOperationException("FFmpeg is required to capture from the selected microphone. Set its executable in Local tools and output.");
            }

            EnsureAssetFolder(rawFolder);
            ffmpegRecordingIdentifier = MakeIdentifier(recordingIdentifier);
            ffmpegRecordingTake = FindNextTake(ffmpegRecordingIdentifier);
            ffmpegRecordingAssetPath = AssetDatabase.GenerateUniqueAssetPath($"{rawFolder}/{ffmpegRecordingIdentifier}_raw_{ffmpegRecordingTake}.wav");
            if (string.IsNullOrWhiteSpace(ffmpegRecordingAssetPath))
            {
                throw new InvalidOperationException("Unity could not create a raw-recording path under " + rawFolder + ".");
            }

            var arguments = $"-y -hide_banner -loglevel error -f dshow -thread_queue_size 512 -i {Quote("audio=" + recordingDevice)} -t {FormatFloat(recordingMaxSeconds)} -ar {RecordingSampleRate} -ac 1 -c:a pcm_s16le {Quote(ToAbsolutePath(ffmpegRecordingAssetPath))}";
            ffmpegRecordingProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = ResolveExecutable(ffmpegPath),
                    Arguments = arguments,
                    CreateNoWindow = true,
                    UseShellExecute = false,
                    RedirectStandardInput = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                }
            };
            if (!ffmpegRecordingProcess.Start())
            {
                throw new InvalidOperationException("FFmpeg did not start microphone capture.");
            }

            recordingStartTime = EditorApplication.timeSinceStartup;
            liveRecordingPeak = 0f;
            lastMicrophonePosition = 0;
            isRecording = true;
            Repaint();
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline microphone start failed: " + exception.Message);
            EditorUtility.DisplayDialog("Microphone recording failed", exception.Message, "OK");
        }
    }

    private void UpdateRecording()
    {
        if (!isRecording)
        {
            return;
        }

        if (ffmpegRecordingProcess != null)
        {
            if (ffmpegRecordingProcess.HasExited || EditorApplication.timeSinceStartup - recordingStartTime >= recordingMaxSeconds)
            {
                StopMicrophoneRecording(true);
            }

            Repaint();
            return;
        }

        UpdateLiveRecordingLevel();

        if (EditorApplication.timeSinceStartup - recordingStartTime >= recordingMaxSeconds)
        {
            StopMicrophoneRecording(true);
            return;
        }

        Repaint();
    }

    private void UpdateLiveRecordingLevel()
    {
        if (activeMicrophoneClip == null)
        {
            return;
        }

        try
        {
            var endFrame = Microphone.GetPosition(recordingDevice);
            if (endFrame < 0)
            {
                return;
            }

            var newFrameCount = endFrame - lastMicrophonePosition;
            if (newFrameCount < 0)
            {
                newFrameCount += activeMicrophoneClip.samples;
            }

            if (newFrameCount <= 0)
            {
                return;
            }

            var latestSamples = ReadRecordingSamples(activeMicrophoneClip, newFrameCount, endFrame);
            var peak = 0f;
            foreach (var sample in latestSamples)
            {
                peak = Mathf.Max(peak, Mathf.Abs(sample));
            }

            liveRecordingPeak = Mathf.Max(peak, liveRecordingPeak * 0.92f);
            lastMicrophonePosition = endFrame;
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Announcement Voice Pipeline could not read the live microphone level: " + exception.Message);
        }
    }

    private static string FormatInputLevel(float peak)
    {
        if (peak < MinimumUsefulRecordingPeak)
        {
            return "No usable signal detected";
        }

        return (20f * Mathf.Log10(Mathf.Max(peak, 0.000001f))).ToString("0.0", CultureInfo.InvariantCulture) + " dB peak";
    }

    private float GetRecordingDurationSeconds()
    {
        if (!isRecording)
        {
            return 0f;
        }

        if (ffmpegRecordingProcess != null)
        {
            return (float)(EditorApplication.timeSinceStartup - recordingStartTime);
        }

        if (activeMicrophoneClip == null)
        {
            return 0f;
        }

        var samplePosition = Microphone.GetPosition(recordingDevice);
        if (samplePosition > 0 && activeMicrophoneClip.frequency > 0)
        {
            return samplePosition / (float)activeMicrophoneClip.frequency;
        }

        return (float)(EditorApplication.timeSinceStartup - recordingStartTime);
    }

    private void StopMicrophoneRecording(bool saveRecording)
    {
        if (!isRecording)
        {
            return;
        }

        if (ffmpegRecordingProcess != null)
        {
            StopFfmpegRecording(saveRecording);
            return;
        }

        var clip = activeMicrophoneClip;
        var captureEndFrame = Microphone.GetPosition(recordingDevice);
        var recordedFrames = clip == null
            ? 0
            : Mathf.Clamp(Mathf.RoundToInt((float)(EditorApplication.timeSinceStartup - recordingStartTime) * clip.frequency), 1, clip.samples);
        float[] recordedSamples = null;
        Exception captureException = null;
        try
        {
            if (clip != null && captureEndFrame >= 0)
            {
                // Copy while the microphone owns the clip. Some device drivers clear or invalidate the
                // capture buffer as soon as Microphone.End is called.
                recordedSamples = ReadRecordingSamples(clip, recordedFrames, captureEndFrame);
            }
        }
        catch (Exception exception)
        {
            captureException = exception;
        }
        finally
        {
            Microphone.End(recordingDevice);
            activeMicrophoneClip = null;
            isRecording = false;
            Repaint();
        }

        if (captureException != null)
        {
            Debug.LogError("Announcement Voice Pipeline microphone capture failed: " + captureException.Message);
            EditorUtility.DisplayDialog("Microphone capture failed", captureException.Message, "OK");
            return;
        }

        if (!saveRecording || clip == null || recordedSamples == null || recordedSamples.Length == 0)
        {
            return;
        }

        try
        {
            var identifier = MakeIdentifier(recordingIdentifier);
            var take = FindNextTake(identifier);
            EnsureAssetFolder(rawFolder);
            // GenerateUniqueAssetPath returns an empty path when its parent folder does not exist.
            // Create the folder first so a save can never resolve to the project directory itself.
            var rawAssetPath = AssetDatabase.GenerateUniqueAssetPath($"{rawFolder}/{identifier}_raw_{take}.wav");
            if (string.IsNullOrWhiteSpace(rawAssetPath))
            {
                throw new InvalidOperationException("Unity could not create a raw-recording path under " + rawFolder + ".");
            }

            var recordingPeak = WriteRecordingWav(recordedSamples, clip.channels, clip.frequency, ToAbsolutePath(rawAssetPath));
            AssetDatabase.Refresh();

            if (recordingPeak < MinimumUsefulRecordingPeak)
            {
                var peakDb = 20f * Mathf.Log10(Mathf.Max(recordingPeak, 0.000001f));
                Debug.LogWarning($"Announcement Voice Pipeline recorded near-silence from '{recordingDevice}' (peak {peakDb:0.0} dB). Select the correct input in the microphone list and confirm Unity has Windows microphone permission before recording again.");
                EditorUtility.DisplayDialog(
                    "No microphone signal detected",
                    $"The recording was saved, but '{recordingDevice}' supplied near-silence ({peakDb:0.0} dB peak).\n\n" +
                    "Choose the correct input in this window and make sure Unity Editor is allowed to use the microphone in Windows Privacy & security > Microphone, then record again.",
                    "OK");
            }

            var line = new VoiceLine
            {
                sourceAssetPath = rawAssetPath,
                identifier = identifier,
                takeNumber = take,
                selected = true
            };
            SetActiveDraft(line);
            recordingTake = FindNextTake(identifier);
            AutomaticallyTranscribe(line);
            SaveSettings();
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AudioClip>(rawAssetPath);
            ShowNotification(new GUIContent(CanTranscribe() ? "Recording saved and transcribed." : "Recording saved. Configure whisper.cpp for automatic transcription."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline recording save failed: " + exception.Message);
            EditorUtility.DisplayDialog("Recording save failed", exception.Message, "OK");
        }
    }

    private void StopFfmpegRecording(bool saveRecording)
    {
        var process = ffmpegRecordingProcess;
        var rawAssetPath = ffmpegRecordingAssetPath;
        var identifier = ffmpegRecordingIdentifier;
        var take = ffmpegRecordingTake;
        ffmpegRecordingProcess = null;
        ffmpegRecordingAssetPath = null;
        ffmpegRecordingIdentifier = null;
        isRecording = false;
        Repaint();

        try
        {
            if (!process.HasExited)
            {
                process.StandardInput.WriteLine("q");
                process.StandardInput.Flush();
                if (!process.WaitForExit(5000))
                {
                    process.Kill();
                    process.WaitForExit();
                }
            }

            var standardOutput = process.StandardOutput.ReadToEnd();
            var standardError = process.StandardError.ReadToEnd();
            if (!saveRecording)
            {
                if (!string.IsNullOrWhiteSpace(rawAssetPath) && File.Exists(ToAbsolutePath(rawAssetPath)))
                {
                    File.Delete(ToAbsolutePath(rawAssetPath));
                }

                return;
            }

            if (process.ExitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg could not capture '{recordingDevice}': {standardError}{standardOutput}");
            }

            if (string.IsNullOrWhiteSpace(rawAssetPath) || !File.Exists(ToAbsolutePath(rawAssetPath)))
            {
                throw new InvalidOperationException("FFmpeg ended without writing the microphone recording.");
            }

            AssetDatabase.ImportAsset(rawAssetPath, ImportAssetOptions.ForceUpdate);
            var recordedClip = AssetDatabase.LoadAssetAtPath<AudioClip>(rawAssetPath);
            var recordingPeak = GetAudioClipPeak(recordedClip);
            if (recordingPeak < MinimumUsefulRecordingPeak)
            {
                var peakDb = 20f * Mathf.Log10(Mathf.Max(recordingPeak, 0.000001f));
                throw new InvalidOperationException($"FFmpeg received near-silence from '{recordingDevice}' ({peakDb:0.0} dB peak).");
            }

            var line = new VoiceLine
            {
                sourceAssetPath = rawAssetPath,
                identifier = identifier,
                takeNumber = take,
                selected = true
            };
            SetActiveDraft(line);
            recordingTake = FindNextTake(identifier);
            AutomaticallyTranscribe(line);
            SaveSettings();
            Selection.activeObject = recordedClip;
            ShowNotification(new GUIContent(CanTranscribe() ? "Recording saved and transcribed." : "Recording saved. Configure whisper.cpp for automatic transcription."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline FFmpeg recording failed: " + exception.Message);
            EditorUtility.DisplayDialog("Microphone recording failed", exception.Message, "OK");
        }
        finally
        {
            process.Dispose();
        }
    }

    private static float GetAudioClipPeak(AudioClip clip)
    {
        if (clip == null)
        {
            throw new InvalidOperationException("Unity could not import the captured WAV.");
        }

        var samples = new float[clip.samples * clip.channels];
        if (!clip.GetData(samples, 0))
        {
            throw new InvalidOperationException("Unity could not read the captured WAV.");
        }

        var peak = 0f;
        foreach (var sample in samples)
        {
            peak = Mathf.Max(peak, Mathf.Abs(sample));
        }

        return peak;
    }

    private void AutomaticallyTranscribe(VoiceLine line)
    {
        if (!CanTranscribe())
        {
            return;
        }

        try
        {
            var transcript = Transcribe(ToAbsolutePath(line.sourceAssetPath));
            if (string.IsNullOrWhiteSpace(transcript))
            {
                return;
            }

            ApplyTranscriptToLine(line, transcript);
            if (line.useTranscribedTitle)
            {
                recordingIdentifier = line.identifier;
                recordingTake = FindNextTake(line.identifier);
            }
        }
        catch (Exception exception)
        {
            Debug.LogWarning("Announcement Voice Pipeline could not automatically transcribe the saved recording: " + exception.Message);
        }
    }

    private static float[] ReadRecordingSamples(AudioClip sourceClip, int frameCount, int endFrame)
    {
        frameCount = Mathf.Clamp(frameCount, 1, sourceClip.samples);
        var channelCount = sourceClip.channels;
        var samples = new float[frameCount * channelCount];
        endFrame = Mathf.Clamp(endFrame, 0, sourceClip.samples - 1);
        var startFrame = (endFrame - frameCount + sourceClip.samples) % sourceClip.samples;
        var framesBeforeWrap = Mathf.Min(frameCount, sourceClip.samples - startFrame);
        if (framesBeforeWrap == frameCount)
        {
            if (!sourceClip.GetData(samples, startFrame))
            {
                throw new InvalidOperationException("Unity could not read the microphone samples.");
            }
        }
        else
        {
            var firstPart = new float[framesBeforeWrap * channelCount];
            var secondPart = new float[(frameCount - framesBeforeWrap) * channelCount];
            if (!sourceClip.GetData(firstPart, startFrame) || !sourceClip.GetData(secondPart, 0))
            {
                throw new InvalidOperationException("Unity could not read the microphone samples.");
            }

            Array.Copy(firstPart, 0, samples, 0, firstPart.Length);
            Array.Copy(secondPart, 0, samples, firstPart.Length, secondPart.Length);
        }

        return samples;
    }

    private static float WriteRecordingWav(float[] samples, int channelCount, int sampleRate, string outputPath)
    {
        using var stream = new FileStream(outputPath, FileMode.Create, FileAccess.Write, FileShare.None);
        using var writer = new BinaryWriter(stream, Encoding.UTF8, true);
        var dataLength = samples.Length * sizeof(short);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataLength);
        writer.Write(Encoding.ASCII.GetBytes("WAVEfmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write((short)channelCount);
        writer.Write(sampleRate);
        writer.Write(sampleRate * channelCount * sizeof(short));
        writer.Write((short)(channelCount * sizeof(short)));
        writer.Write((short)16);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataLength);
        var peak = 0f;
        foreach (var sample in samples)
        {
            var clampedSample = Mathf.Clamp(sample, -1f, 1f);
            peak = Mathf.Max(peak, Mathf.Abs(clampedSample));
            writer.Write((short)Mathf.RoundToInt(clampedSample * short.MaxValue));
        }

        return peak;
    }

    private static void PreviewAsset(string assetPath)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(assetPath);
        if (clip == null)
        {
            Debug.LogWarning("Announcement Voice Pipeline could not load preview clip at " + assetPath);
            return;
        }

        StopPreview();
        if (PlayPreviewClipMethod != null)
        {
            PlayPreviewClipMethod.Invoke(null, new object[] { clip, 0, false });
            return;
        }

        Selection.activeObject = clip;
        EditorGUIUtility.PingObject(clip);
        Debug.LogWarning("Unity's preview API was unavailable. Select the highlighted AudioClip and use the Inspector preview instead.");
    }

    private static void StopPreview()
    {
        StopAllPreviewClipsMethod?.Invoke(null, null);
    }

    private void ApplyTranscriptToLine(VoiceLine line)
    {
        ApplyTranscriptToLine(line, line.transcript);
    }

    /// <summary>
    /// Stores the recognized text for reference, but only uses it as the filename suggestion when
    /// the line has not been explicitly switched to a manual title.
    /// </summary>
    private void ApplyTranscriptToLine(VoiceLine line, string transcript)
    {
        line.transcript = transcript;
        if (!line.useTranscribedTitle || string.IsNullOrWhiteSpace(transcript))
        {
            return;
        }

        line.identifier = MakeIdentifier(transcript);
        line.takeNumber = FindNextTake(line.identifier, line);
        RenameRawSourceToMatchLine(line);
    }

    private void RenameRawSourceToMatchLine(VoiceLine line)
    {
        if (string.IsNullOrWhiteSpace(line.sourceAssetPath) ||
            !line.sourceAssetPath.StartsWith(rawFolder + "/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var destinationPath = $"{rawFolder}/{MakeIdentifier(line.identifier)}_raw_{Mathf.Max(0, line.takeNumber)}.wav";
        if (string.Equals(line.sourceAssetPath, destinationPath, StringComparison.OrdinalIgnoreCase) || AssetExists(destinationPath))
        {
            return;
        }

        var moveError = AssetDatabase.MoveAsset(line.sourceAssetPath, destinationPath);
        if (string.IsNullOrEmpty(moveError))
        {
            line.sourceAssetPath = destinationPath;
        }
        else
        {
            Debug.LogWarning("Announcement Voice Pipeline could not rename the raw source: " + moveError);
        }
    }

    private void TranscribeSelected()
    {
        var selectedLines = lines.Where(line => line.selected).ToArray();
        if (selectedLines.Length == 0)
        {
            return;
        }

        try
        {
            foreach (var line in selectedLines)
            {
                if (string.IsNullOrEmpty(line.sourceAssetPath))
                {
                    Debug.LogWarning("Announcement Voice Pipeline: a selected line needs a WAV recording before it can be transcribed.");
                    continue;
                }

                var transcript = Transcribe(ToAbsolutePath(line.sourceAssetPath));
                if (string.IsNullOrWhiteSpace(transcript))
                {
                    Debug.LogWarning($"Announcement Voice Pipeline: no transcript was returned for {line.sourceAssetPath}.");
                    continue;
                }

                ApplyTranscriptToLine(line, transcript);
            }
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline transcription failed: " + exception.Message);
            EditorUtility.DisplayDialog("Transcription failed", exception.Message, "OK");
        }
    }

    private void ConvertSelectedAndPreview()
    {
        if (!ValidateOutputFolder())
        {
            return;
        }

        var selectedLines = lines.Where(line => line.selected).ToArray();
        if (selectedLines.Length == 0)
        {
            return;
        }

        var missingSources = selectedLines.Where(line => string.IsNullOrEmpty(line.sourceAssetPath)).ToArray();
        if (missingSources.Length > 0)
        {
            EditorUtility.DisplayDialog("Recording required", $"{missingSources.Length} selected line(s) do not have a WAV source yet. Add recordings first.", "OK");
            return;
        }

        if (!AreOutputNamesUnique(selectedLines))
        {
            EditorUtility.DisplayDialog("Duplicate output names", "Each selected line needs a unique Line ID + Take pair.", "OK");
            return;
        }

        try
        {
            EnsureAssetFolder(outputFolder);
            foreach (var line in selectedLines)
            {
                var outputAssetPath = BuildOutputAssetPath(line);
                ProcessLine(line, outputAssetPath);
                line.lastOutputAssetPath = outputAssetPath;
            }

            AssetDatabase.Refresh();
            AssetDatabase.SaveAssets();
            var firstOutput = selectedLines[0].lastOutputAssetPath;
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AudioClip>(firstOutput);
            PreviewAsset(firstOutput);
            ShowNotification(new GUIContent($"Previewed {selectedLines.Length} announcement line(s). Press Done selected to publish."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline processing failed: " + exception.Message);
            EditorUtility.DisplayDialog("Announcement processing failed", exception.Message, "OK");
        }
    }

    private string Transcribe(string inputPath)
    {
        var outputBasePath = Path.Combine(Path.GetTempPath(), "cqc-transcript-" + Guid.NewGuid().ToString("N"));
        var textPath = outputBasePath + ".txt";
        var transcriptionInputPath = outputBasePath + ".wav";
        try
        {
            var conversionResult = RunProcess(ffmpegPath, $"-y -hide_banner -loglevel error -i {Quote(inputPath)} -ar 16000 -ac 1 -c:a pcm_s16le {Quote(transcriptionInputPath)}", true);
            if (conversionResult.exitCode != 0)
            {
                throw new InvalidOperationException($"FFmpeg could not prepare the recording for local transcription: {conversionResult.standardError}");
            }

            var result = RunProcess(whisperPath, $"-m {Quote(ResolveLocalPath(whisperModelPath))} -f {Quote(transcriptionInputPath)} -l en -otxt -of {Quote(outputBasePath)} --no-timestamps", true);
            if (result.exitCode != 0)
            {
                throw new InvalidOperationException($"whisper.cpp returned {result.exitCode}: {result.standardError}");
            }

            if (!File.Exists(textPath))
            {
                throw new InvalidOperationException("whisper.cpp completed but did not create its .txt transcript file.");
            }

            return string.Join(" ", File.ReadAllLines(textPath).Select(line => line.Trim()).Where(line => !string.IsNullOrEmpty(line))).Trim();
        }
        finally
        {
            if (File.Exists(textPath))
            {
                File.Delete(textPath);
            }

            if (File.Exists(transcriptionInputPath))
            {
                File.Delete(transcriptionInputPath);
            }
        }
    }

    private void FinishSelectedLines()
    {
        var selectedLines = lines.Where(line => line.selected && AssetExists(line.lastOutputAssetPath)).ToArray();
        if (selectedLines.Length == 0)
        {
            return;
        }

        try
        {
            EnsureAssetFolder(announcementLibraryFolder);
            foreach (var line in selectedLines)
            {
                var identifier = MakeIdentifier(line.identifier);
                var destinationPath = $"{announcementLibraryFolder}/{identifier}_{Mathf.Max(0, line.takeNumber)}.wav";
                var finalPath = MoveOrReplaceAsset(line.lastOutputAssetPath, destinationPath);
                ConfigureForUnityPlayback(finalPath);
                if (addConvertedToAddressables)
                {
                    AddToAddressables(finalPath);
                }
                else
                {
                    RemoveFromAddressables(finalPath);
                }

                line.lastOutputAssetPath = finalPath;
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            var firstOutput = selectedLines[0].lastOutputAssetPath;
            Selection.activeObject = AssetDatabase.LoadAssetAtPath<AudioClip>(firstOutput);
            lines.Clear();
            ShowNotification(new GUIContent($"Published {selectedLines.Length} announcement take(s)."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline publishing failed: " + exception.Message);
            EditorUtility.DisplayDialog("Announcement publishing failed", exception.Message, "OK");
        }
    }

    private void ReprocessAllRawClips()
    {
        if (!ValidateOutputFolder())
        {
            return;
        }

        var rawFolderPath = ToAbsolutePath(rawFolder);
        if (!Directory.Exists(rawFolderPath))
        {
            EditorUtility.DisplayDialog("No raw recordings", "The raw-recordings folder does not exist yet.", "OK");
            return;
        }

        var replacements = new List<(VoiceLine line, string finalAssetPath)>();
        var missingFinals = 0;
        foreach (var rawFilePath in Directory.EnumerateFiles(rawFolderPath, "*.wav", SearchOption.TopDirectoryOnly))
        {
            if (!TryGetRawAnnouncementTake(Path.GetFileNameWithoutExtension(rawFilePath), out var identifier, out var takeNumber))
            {
                continue;
            }

            var rawAssetPath = ToAssetPath(rawFilePath);
            var finalAssetPath = GetFinalClipAssetPath(identifier, takeNumber);
            if (rawAssetPath == null || string.IsNullOrWhiteSpace(finalAssetPath))
            {
                missingFinals++;
                continue;
            }

            replacements.Add((new VoiceLine
            {
                sourceAssetPath = rawAssetPath,
                identifier = identifier,
                takeNumber = takeNumber,
                trimStartSeconds = 0f,
                trimEndSeconds = -1f
            }, finalAssetPath));
        }

        if (replacements.Count == 0)
        {
            EditorUtility.DisplayDialog("No final clips to replace", "No raw files had a matching published clip. Raw files are never published by this action; save a draft first.", "OK");
            return;
        }

        var message = $"Reprocess {replacements.Count} published clip(s) using the current filter settings?\n\n" +
                      "Each final WAV is overwritten in place. Its Unity .meta file, GUID, Addressables entry, and Audio Random Container references are preserved.";
        if (missingFinals > 0)
        {
            message += $"\n\n{missingFinals} raw clip(s) without a published counterpart will be skipped.";
        }

        if (!EditorUtility.DisplayDialog("Reprocess all raw clips", message, "Reprocess", "Cancel"))
        {
            return;
        }

        try
        {
            var completed = 0;
            foreach (var replacement in replacements)
            {
                var temporaryOutputPath = Path.Combine(Path.GetTempPath(), "cqc-announcement-reprocess-" + Guid.NewGuid().ToString("N") + ".wav");
                try
                {
                    ProcessLine(replacement.line, temporaryOutputPath);
                    File.Copy(temporaryOutputPath, ToAbsolutePath(replacement.finalAssetPath), true);
                    AssetDatabase.ImportAsset(replacement.finalAssetPath, ImportAssetOptions.ForceUpdate);
                    ConfigureForUnityPlayback(replacement.finalAssetPath);
                    completed++;
                }
                finally
                {
                    if (File.Exists(temporaryOutputPath))
                    {
                        File.Delete(temporaryOutputPath);
                    }
                }
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ShowNotification(new GUIContent($"Reprocessed {completed} published clip(s) without changing GUIDs."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline bulk reprocess failed: " + exception.Message);
            EditorUtility.DisplayDialog("Bulk reprocess failed", exception.Message, "OK");
        }
    }

    private void ProcessLine(VoiceLine line, string outputAssetPath)
    {
        var inputPath = ToAbsolutePath(line.sourceAssetPath);
        var outputPath = ToAbsolutePath(outputAssetPath);
        var outputDirectory = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrEmpty(outputDirectory))
        {
            Directory.CreateDirectory(outputDirectory);
        }

        var sourceClip = AssetDatabase.LoadAssetAtPath<AudioClip>(line.sourceAssetPath);
        var arguments = $"-y -hide_banner -loglevel error -i {Quote(inputPath)} -filter:a {Quote(BuildFilterChain(line, sourceClip))} -ar 48000 -ac 1 -c:a pcm_s16le {Quote(outputPath)}";
        var result = RunProcess(ffmpegPath, arguments, true);
        if (result.exitCode != 0)
        {
            throw new InvalidOperationException($"FFmpeg returned {result.exitCode}: {result.standardError}");
        }
    }

    private static void ConfigureForUnityPlayback(string assetPath)
    {
        var importer = AssetImporter.GetAtPath(assetPath) as AudioImporter;
        if (importer == null)
        {
            throw new InvalidOperationException("Unity could not find an AudioImporter for " + assetPath);
        }

        var sampleSettings = importer.defaultSampleSettings;
        sampleSettings.loadType = AudioClipLoadType.DecompressOnLoad;
        sampleSettings.compressionFormat = AudioCompressionFormat.Vorbis;
        sampleSettings.quality = 0.75f;
        sampleSettings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
        sampleSettings.preloadAudioData = true;
        importer.forceToMono = true;
        importer.loadInBackground = false;
        importer.ambisonic = false;
        importer.defaultSampleSettings = sampleSettings;
        importer.SaveAndReimport();
    }

    private void AddToAddressables(string assetPath)
    {
        var addressableSettings = AddressableAssetSettingsDefaultObject.Settings;
        if (addressableSettings == null)
        {
            throw new InvalidOperationException("Addressables is installed but its settings asset could not be found.");
        }

        var groupName = string.IsNullOrWhiteSpace(addressablesGroupName) ? "Announcements" : addressablesGroupName.Trim();
        var group = addressableSettings.FindGroup(groupName);
        if (group == null)
        {
            group = addressableSettings.CreateGroup(groupName, false, false, true, addressableSettings.DefaultGroup?.Schemas);
        }

        var guid = AssetDatabase.AssetPathToGUID(assetPath);
        if (string.IsNullOrWhiteSpace(guid))
        {
            throw new InvalidOperationException("Unity could not find a GUID for " + assetPath);
        }

        var entry = addressableSettings.CreateOrMoveEntry(guid, group, false, false);
        entry.address = "Announcements/" + Path.GetFileNameWithoutExtension(assetPath);
        addressableSettings.SetDirty(AddressableAssetSettings.ModificationEvent.EntryMoved, entry, true);
    }

    private static void RemoveFromAddressables(string assetPath)
    {
        var addressableSettings = AddressableAssetSettingsDefaultObject.Settings;
        if (addressableSettings == null)
        {
            return;
        }

        var guid = AssetDatabase.AssetPathToGUID(assetPath);
        if (!string.IsNullOrWhiteSpace(guid))
        {
            addressableSettings.RemoveAssetEntry(guid, true);
        }
    }

    /// <summary>
    /// Explicitly creates or refreshes built-in Audio Random Containers from already-published clips.
    /// Preview/staging files are intentionally excluded so this action never publishes unfinished work.
    /// </summary>
    private void CreateRandomAudioContainers()
    {
        try
        {
            AssetDatabase.Refresh();
            var titles = GetPublishedAnnouncementTitlesOnDisk();
            foreach (var title in titles)
            {
                OrganizeAnnouncementTitle(title, Array.Empty<string>());
            }

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            ShowNotification(new GUIContent($"Created or refreshed containers for {titles.Count} published title(s)."));
        }
        catch (Exception exception)
        {
            Debug.LogError("Announcement Voice Pipeline could not create containers: " + exception.Message);
            EditorUtility.DisplayDialog("Create containers failed", exception.Message, "OK");
        }
    }

    private HashSet<string> GetPublishedAnnouncementTitlesOnDisk()
    {
        var titles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var libraryPath = ToAbsolutePath(announcementLibraryFolder);
        AddTitlesFromWavFolder(libraryPath, titles);
        if (Directory.Exists(libraryPath))
        {
            foreach (var titleFolder in Directory.EnumerateDirectories(libraryPath, "*", SearchOption.TopDirectoryOnly))
            {
                AddTitlesFromWavFolder(Path.Combine(titleFolder, RandomRecordingsFolderName), titles);
            }
        }

        var containersPath = ToAbsolutePath(RandomContainersFolder);
        if (Directory.Exists(containersPath))
        {
            foreach (var containerPath in Directory.EnumerateFiles(containersPath, "*.asset", SearchOption.TopDirectoryOnly))
            {
                var identifier = Path.GetFileNameWithoutExtension(containerPath);
                if (!string.IsNullOrWhiteSpace(identifier))
                {
                    titles.Add(MakeIdentifier(identifier));
                }
            }
        }

        return titles;
    }

    private static void AddTitlesFromWavFolder(string folderPath, ISet<string> titles)
    {
        if (!Directory.Exists(folderPath))
        {
            return;
        }

        foreach (var wavPath in Directory.EnumerateFiles(folderPath, "*.wav", SearchOption.TopDirectoryOnly))
        {
            if (TryGetAnnouncementTitle(Path.GetFileNameWithoutExtension(wavPath), out var title))
            {
                titles.Add(title);
            }
        }
    }

    private IEnumerable<string> GetStagedAnnouncementPaths(string identifier)
    {
        var stagingFolder = ToAbsolutePath(outputFolder);
        if (!Directory.Exists(stagingFolder))
        {
            return Array.Empty<string>();
        }

        return Directory.EnumerateFiles(stagingFolder, identifier + "_*.wav", SearchOption.TopDirectoryOnly)
            .Select(ToAssetPath)
            .Where(path => path != null)
            .Cast<string>()
            .ToArray();
    }

    private static bool TryGetAnnouncementTitle(string filenameWithoutExtension, out string title)
    {
        title = string.Empty;
        var separatorIndex = filenameWithoutExtension.LastIndexOf('_');
        if (separatorIndex <= 0 || separatorIndex == filenameWithoutExtension.Length - 1)
        {
            return false;
        }

        var takeText = filenameWithoutExtension.Substring(separatorIndex + 1);
        if (!int.TryParse(takeText, NumberStyles.None, CultureInfo.InvariantCulture, out _))
        {
            return false;
        }

        title = MakeIdentifier(filenameWithoutExtension.Substring(0, separatorIndex));
        return true;
    }

    private static bool TryGetAnnouncementTake(string filenameWithoutExtension, out string identifier, out int takeNumber)
    {
        identifier = string.Empty;
        takeNumber = 0;
        if (!TryGetAnnouncementTitle(filenameWithoutExtension, out identifier))
        {
            return false;
        }

        var separatorIndex = filenameWithoutExtension.LastIndexOf('_');
        return int.TryParse(filenameWithoutExtension.Substring(separatorIndex + 1), NumberStyles.None, CultureInfo.InvariantCulture, out takeNumber);
    }

    private static bool TryGetRawAnnouncementTake(string filenameWithoutExtension, out string identifier, out int takeNumber)
    {
        identifier = string.Empty;
        takeNumber = 0;
        var rawMarkerIndex = filenameWithoutExtension.LastIndexOf("_raw_", StringComparison.OrdinalIgnoreCase);
        if (rawMarkerIndex <= 0 || rawMarkerIndex + 5 >= filenameWithoutExtension.Length)
        {
            return false;
        }

        identifier = MakeIdentifier(filenameWithoutExtension.Substring(0, rawMarkerIndex));
        return int.TryParse(filenameWithoutExtension.Substring(rawMarkerIndex + 5), NumberStyles.None, CultureInfo.InvariantCulture, out takeNumber);
    }

    /// <summary>
    /// Keeps final announcement assets in a predictable layout. A single clip lives directly in the library;
    /// two or more clips live in an inner Random Recordings folder and are represented by Unity's built-in
    /// Audio Random Container asset.
    /// </summary>
    private Dictionary<string, string> OrganizeAnnouncementTitle(string identifier, IEnumerable<string> stagedPaths)
    {
        identifier = MakeIdentifier(identifier);
        EnsureAssetFolder(announcementLibraryFolder);

        var originalStagedPaths = stagedPaths.Where(AssetExists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var currentPaths = GetAnnouncementClipPaths(identifier)
            .Concat(originalStagedPaths)
            // A fresh staging file with the same take name replaces the existing final take rather than creating a new variant.
            .GroupBy(Path.GetFileName, StringComparer.OrdinalIgnoreCase)
            .Select(group => group.Last())
            .ToArray();
        var relocationMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        if (currentPaths.Length == 0)
        {
            TrashRandomContainer(identifier);
            return relocationMap;
        }

        if (currentPaths.Length == 1)
        {
            var sourcePath = currentPaths[0];
            var destinationPath = $"{announcementLibraryFolder}/{Path.GetFileName(sourcePath)}";
            var finalPath = MoveOrReplaceAsset(sourcePath, destinationPath);
            relocationMap[sourcePath] = finalPath;
            ConfigureForUnityPlayback(finalPath);
            TrashRandomContainer(identifier);
            if (addConvertedToAddressables)
            {
                AddToAddressables(finalPath);
            }
            else
            {
                RemoveFromAddressables(finalPath);
            }

            return relocationMap;
        }

        var recordingsFolder = GetRandomRecordingsFolder(identifier);
        EnsureAssetFolder(recordingsFolder);
        foreach (var sourcePath in currentPaths)
        {
            var destinationPath = $"{recordingsFolder}/{Path.GetFileName(sourcePath)}";
            var finalPath = MoveOrReplaceAsset(sourcePath, destinationPath);
            relocationMap[sourcePath] = finalPath;
        }

        AssetDatabase.Refresh();
        var randomClipPaths = GetRandomRecordingPaths(identifier);
        foreach (var randomClipPath in randomClipPaths)
        {
            ConfigureForUnityPlayback(randomClipPath);
            RemoveFromAddressables(randomClipPath);
        }

        var randomContainer = CreateOrUpdateBuiltInRandomContainer(identifier, randomClipPaths);
        var randomContainerPath = AssetDatabase.GetAssetPath(randomContainer);
        if (addConvertedToAddressables)
        {
            AddToAddressables(randomContainerPath);
        }
        else
        {
            RemoveFromAddressables(randomContainerPath);
        }

        return relocationMap;
    }

    private IEnumerable<string> GetAnnouncementClipPaths(string identifier)
    {
        var directFolder = ToAbsolutePath(announcementLibraryFolder);
        var directPaths = Directory.Exists(directFolder)
            ? Directory.EnumerateFiles(directFolder, identifier + "_*.wav", SearchOption.TopDirectoryOnly).Select(ToAssetPath).Where(path => path != null)
            : Enumerable.Empty<string>();
        return directPaths.Concat(GetRandomRecordingPaths(identifier));
    }

    private string[] GetRandomRecordingPaths(string identifier)
    {
        var recordingsFolder = ToAbsolutePath(GetRandomRecordingsFolder(identifier));
        return Directory.Exists(recordingsFolder)
            ? Directory.EnumerateFiles(recordingsFolder, identifier + "_*.wav", SearchOption.TopDirectoryOnly)
                .Select(ToAssetPath).Where(path => path != null).ToArray()
            : Array.Empty<string>();
    }

    private string GetRandomRecordingsFolder(string identifier)
    {
        return $"{announcementLibraryFolder}/{identifier}/{RandomRecordingsFolderName}";
    }

    private string GetFinalClipAssetPath(string identifier, int takeNumber)
    {
        var fileName = $"{identifier}_{Mathf.Max(0, takeNumber)}.wav";
        var directPath = $"{announcementLibraryFolder}/{fileName}";
        if (AssetExists(directPath))
        {
            return directPath;
        }

        var randomPath = $"{GetRandomRecordingsFolder(identifier)}/{fileName}";
        return AssetExists(randomPath) ? randomPath : string.Empty;
    }

    private string MoveOrReplaceAsset(string sourcePath, string destinationPath)
    {
        if (string.Equals(sourcePath, destinationPath, StringComparison.OrdinalIgnoreCase))
        {
            return destinationPath;
        }

        EnsureAssetFolder(Path.GetDirectoryName(destinationPath)?.Replace('\\', '/') ?? announcementLibraryFolder);
        if (AssetExists(destinationPath))
        {
            File.Copy(ToAbsolutePath(sourcePath), ToAbsolutePath(destinationPath), true);
            AssetDatabase.ImportAsset(destinationPath, ImportAssetOptions.ForceUpdate);
            AssetDatabase.DeleteAsset(sourcePath);
            return destinationPath;
        }

        var moveError = AssetDatabase.MoveAsset(sourcePath, destinationPath);
        if (!string.IsNullOrEmpty(moveError))
        {
            throw new InvalidOperationException($"Unity could not move {sourcePath} to {destinationPath}: {moveError}");
        }

        return destinationPath;
    }

    private UnityEngine.Object CreateOrUpdateBuiltInRandomContainer(string identifier, IEnumerable<string> randomClipPaths)
    {
        EnsureAssetFolder(RandomContainersFolder);
        var containerPath = $"{RandomContainersFolder}/{identifier}.asset";
        var clips = randomClipPaths.Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path)).Where(clip => clip != null).ToArray();
        var container = AssetDatabase.LoadMainAssetAtPath(containerPath);
        if (container == null)
        {
            CreateBuiltInRandomContainer(containerPath, clips);
            container = AssetDatabase.LoadMainAssetAtPath(containerPath);
        }

        if (container == null)
        {
            throw new InvalidOperationException("Unity did not create the Audio Random Container at " + containerPath);
        }

        SetBuiltInRandomContainerClips(container, clips);
        EditorUtility.SetDirty(container);
        AssetDatabase.SaveAssetIfDirty(container);
        return container;
    }

    private static void CreateBuiltInRandomContainer(string containerPath, AudioClip[] clips)
    {
        var callbackType = typeof(Editor).Assembly.GetType("UnityEditor.ProjectWindowCallback.DoCreateAudioRandomContainer");
        var createMethod = callbackType?.GetMethod("CreateAudioRandomContainerFromSelectedClips", BindingFlags.Instance | BindingFlags.NonPublic);
        var selectionField = callbackType?.GetField("selection", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
        if (callbackType == null || createMethod == null || selectionField == null)
        {
            throw new InvalidOperationException("This Unity version does not expose the built-in Audio Random Container creation API.");
        }

        if (!typeof(ScriptableObject).IsAssignableFrom(callbackType))
        {
            throw new InvalidOperationException("Unity's Audio Random Container callback is not a ScriptableObject in this Editor version.");
        }

        var callback = ScriptableObject.CreateInstance(callbackType);
        selectionField.SetValue(callback, clips.Cast<UnityEngine.Object>().ToArray());
        createMethod.Invoke(callback, new object[] { containerPath });
    }

    private static void SetBuiltInRandomContainerClips(UnityEngine.Object container, AudioClip[] clips)
    {
        var audioAssembly = typeof(AudioClip).Assembly;
        var containerType = audioAssembly.GetType("UnityEngine.Audio.AudioRandomContainer");
        var elementType = audioAssembly.GetType("UnityEngine.Audio.AudioContainerElement");
        if (containerType == null || elementType == null || !containerType.IsInstanceOfType(container))
        {
            throw new InvalidOperationException("The selected asset is not Unity's built-in Audio Random Container.");
        }

        var elements = Array.CreateInstance(elementType, clips.Length);
        var clipProperty = elementType.GetProperty("audioClip", BindingFlags.Instance | BindingFlags.Public);
        var enabledProperty = elementType.GetProperty("enabled", BindingFlags.Instance | BindingFlags.Public);
        for (var index = 0; index < clips.Length; index++)
        {
            var element = Activator.CreateInstance(elementType, true);
            clipProperty?.SetValue(element, clips[index]);
            enabledProperty?.SetValue(element, true);
            elements.SetValue(element, index);
        }

        containerType.GetProperty("elements", BindingFlags.Instance | BindingFlags.Public)?.SetValue(container, elements);
        containerType.GetProperty("avoidRepeatingLast", BindingFlags.Instance | BindingFlags.Public)?.SetValue(container, 1);
        SetEnumProperty(containerType, container, "playbackMode", "Random");
        SetEnumProperty(containerType, container, "triggerMode", "Manual");
    }

    private static void SetEnumProperty(Type containerType, UnityEngine.Object container, string propertyName, string valueName)
    {
        var property = containerType.GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        if (property?.PropertyType.IsEnum == true)
        {
            property.SetValue(container, Enum.Parse(property.PropertyType, valueName));
        }
    }

    private void TrashRandomContainer(string identifier)
    {
        var containerPath = $"{RandomContainersFolder}/{identifier}.asset";
        if (AssetExists(containerPath))
        {
            RemoveFromAddressables(containerPath);
            AssetDatabase.MoveAssetToTrash(containerPath);
        }
    }

    private static bool AssetExists(string assetPath)
    {
        return !string.IsNullOrWhiteSpace(assetPath) && AssetDatabase.LoadMainAssetAtPath(assetPath) != null;
    }

    private string BuildFilterChain()
    {
        return BuildFilterChain(null, null);
    }

    private string BuildFilterChain(VoiceLine line, AudioClip sourceClip)
    {
        var pitchRatio = Mathf.Pow(2f, pitchSemitones / 12f);
        var retimeRatio = 1f / pitchRatio;
        var filters = new List<string>();
        if (line != null && sourceClip != null && sourceClip.length > 0f)
        {
            var start = Mathf.Clamp(line.trimStartSeconds, 0f, sourceClip.length);
            var end = line.trimEndSeconds < 0f ? sourceClip.length : Mathf.Clamp(line.trimEndSeconds, start + 0.001f, sourceClip.length);
            filters.Add($"atrim=start={FormatFloat(start)}:end={FormatFloat(end)}");
            filters.Add("asetpts=PTS-STARTPTS");
        }

        if (noiseSuppressionEnabled && noiseReductionDb > 0.01f)
        {
            filters.Add($"afftdn=nr={FormatFloat(noiseReductionDb)}:nf={FormatFloat(silenceThresholdDb)}");
        }

        if (deEssAmount >= 0.001f)
        {
            // FFmpeg's deesser runs before pitch shifting and bit crushing, preventing sibilants from
            // becoming piercing while leaving the subsequent synthetic processing fully deterministic.
            var maximumReduction = Mathf.Lerp(0.25f, 0.9f, deEssAmount);
            filters.Add($"deesser=i={FormatFloat(deEssAmount)}:m={FormatFloat(maximumReduction)}:f={FormatFloat(deEssFocus)}:s=o");
        }

        if (robotVoiceEnabled)
        {
            // Body size: shift the vocal resonances (formants) to disguise the speaker.
            if (Mathf.Abs(robotFormantShift - 1f) > 0.001f)
            {
                filters.Add($"rubberband=pitch={FormatFloat(robotFormantShift)}:formant=shifted:pitchq=quality");
            }

            // Robotisation: zero the phase of every FFT frame. The speaker's pitch disappears and the frame
            // hop becomes the new pitch (hop = sample rate / pitch), leaving the words intelligible.
            const int robotWindow = 2048;
            var hop = Mathf.Clamp(Mathf.RoundToInt(48000f / Mathf.Max(1f, robotPitchHz)), 64, robotWindow - 64);
            filters.Add("aresample=48000");
            filters.Add($"afftfilt=real='hypot(re,im)':imag='0':win_size={robotWindow}:overlap={FormatFloat(1f - hop / (float)robotWindow)}");

            // Announcer EQ: chest, less boxiness, presence.
            filters.Add("lowshelf=f=120:g=4,equalizer=f=350:t=q:w=1:g=-2,equalizer=f=2500:t=q:w=1:g=3");
        }

        filters.AddRange(new[]
        {
            $"asetrate={FormatFloat(48000f * pitchRatio)}",
            "aresample=48000",
            $"atempo={FormatFloat(retimeRatio)}",
            $"highpass=f={FormatFloat(highPassHz)}",
            $"lowpass=f={FormatFloat(lowPassHz)}",
            $"acompressor=threshold={FormatFloat(compressorThresholdDb)}dB:ratio={FormatFloat(compressorRatio)}:attack=5:release=80",
        });

        if (lowMidBodyGainDb >= 0.01f)
        {
            filters.Add($"equalizer=f=250:t=q:w=1.2:g={FormatFloat(lowMidBodyGainDb)}");
        }

        if (robotVoiceEnabled && robotMetalAmount >= 0.01f)
        {
            filters.Add($"flanger=delay=0.6:depth=0:regen={FormatFloat(robotMetalAmount * 100f)}:width=60:speed=0.1");
        }

        if (syntheticCarrierHz >= 20f && syntheticCarrierDepth >= 0.001f)
        {
            // FFmpeg's tremolo filter becomes a ring modulator above 20 Hz. This is a deterministic
            // carrier effect, not a generated voice transformation.
            filters.Add($"tremolo=f={FormatFloat(syntheticCarrierHz)}:d={FormatFloat(syntheticCarrierDepth)}");
        }

        if (bitCrusherMix >= 0.001f)
        {
            filters.Add($"acrusher=bits={Mathf.Clamp(bitCrusherBits, 1, 16)}:mode=lin:aa=0:samples={Mathf.Clamp(bitCrusherSamples, 1, 64)}:mix={FormatFloat(bitCrusherMix)}");
        }

        if (Mathf.Abs(spectralShiftHz) >= 0.1f)
        {
            filters.Add($"afreqshift=shift={FormatFloat(spectralShiftHz)}");
        }

        if (paReflectionMs >= 1f && paReflectionGain >= 0.001f)
        {
            // The second aecho argument is output gain, so keep it at unity. The user slider controls only the reflection decay.
            filters.Add($"aecho=0.8:1:{FormatFloat(paReflectionMs)}:{FormatFloat(paReflectionGain)}");
        }

        if (robotVoiceEnabled)
        {
            filters.Add("loudnorm=I=-16:TP=-1.5:LRA=7");
        }

        filters.Add($"volume={FormatFloat(outputGainDb)}dB");
        filters.Add("alimiter=limit=0.95");
        return string.Join(",", filters);
    }

    private string BuildAudacityRecipe()
    {
        return $"1. Noise Reduction: {noiseReductionDb:0} dB reduction using a quiet room-tone selection.\n" +
               $"2. De-ess: amount {deEssAmount * 100f:0}%, focus {deEssFocus * 100f:0}%.\n" +
               "3. Use the per-take Keep range in this window to trim only the start/end you choose.\n" +
               $"4. Pitch and Tempo: Change Pitch by {pitchSemitones:+0.0;-0.0} semitones (leave tempo unchanged).\n" +
               $"5. Filter Curve EQ: high-pass around {highPassHz:0} Hz, add {lowMidBodyGainDb:0.0} dB around 250 Hz for body, then roll off above {lowPassHz:0} Hz.\n" +
               $"6. Compressor: threshold {compressorThresholdDb:0} dB, ratio {compressorRatio:0.0}:1, attack 5 ms, release 80 ms.\n" +
               $"7. Synthetic carrier/ring modulation: {syntheticCarrierHz:0} Hz, depth {syntheticCarrierDepth * 100f:0}%.\n" +
               $"8. Bit crusher: {bitCrusherMix * 100f:0}% mix, {bitCrusherBits} bits, {bitCrusherSamples}x sample hold.\n" +
               $"9. Alien spectral shift: {spectralShiftHz:0} Hz.\n" +
               $"10. Echo: {paReflectionMs:0} ms delay, {paReflectionGain * 100f:0}% decay/gain (very subtle).\n" +
               $"11. Gain/limit: {outputGainDb:0} dB followed by a -0.4 dB limiter.\n\n" +
               "Export as mono, 48 kHz, 16-bit WAV. Name takes as <LineId>_<Take>.wav, e.g. CaptureTheFlag_0.wav.";
    }

    private bool CanTranscribe()
    {
        return IsExecutableAvailable(ffmpegPath) && IsExecutableAvailable(whisperPath) &&
               !string.IsNullOrWhiteSpace(whisperModelPath) && File.Exists(ResolveLocalPath(whisperModelPath));
    }

    private bool ValidateOutputFolder()
    {
        if (string.IsNullOrWhiteSpace(ffmpegPath))
        {
            EditorUtility.DisplayDialog("FFmpeg is required", "Set FFmpeg executable to ffmpeg on PATH or its local executable path.", "OK");
            return false;
        }

        if (ToAssetPath(ToAbsolutePath(outputFolder)) == null)
        {
            EditorUtility.DisplayDialog("Output must be in Assets", "Set the output folder to a path inside this project's Assets directory.", "OK");
            return false;
        }

        return true;
    }

    private bool AreOutputNamesUnique(IEnumerable<VoiceLine> selectedLines)
    {
        return selectedLines.Select(BuildOutputAssetPath).Distinct(StringComparer.OrdinalIgnoreCase).Count() == selectedLines.Count();
    }

    private string BuildOutputAssetPath(VoiceLine line)
    {
        return $"{outputFolder.TrimEnd('/', '\\')}/{MakeIdentifier(line.identifier)}_{Mathf.Max(0, line.takeNumber)}.wav";
    }

    private int FindNextTake(string identifier, VoiceLine lineToIgnore = null)
    {
        var usedTakes = GetUsedTakes(identifier, lineToIgnore);
        var nextTake = 0;
        while (usedTakes.Contains(nextTake))
        {
            nextTake++;
        }

        return nextTake;
    }

    private HashSet<int> GetUsedTakes(string identifier, VoiceLine lineToIgnore = null)
    {
        identifier = MakeIdentifier(identifier);
        var usedTakes = lines.Where(line => !ReferenceEquals(line, lineToIgnore) && string.Equals(MakeIdentifier(line.identifier), identifier, StringComparison.OrdinalIgnoreCase))
            .Select(line => line.takeNumber)
            .ToHashSet();

        var foldersToScan = new[]
        {
            ToAbsolutePath(outputFolder),
            ToAbsolutePath(announcementLibraryFolder),
            ToAbsolutePath(GetRandomRecordingsFolder(identifier))
        };
        foreach (var folderPath in foldersToScan.Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            var filePrefix = identifier + "_";
            foreach (var filePath in Directory.EnumerateFiles(folderPath, "*.wav", SearchOption.TopDirectoryOnly))
            {
                var fileName = Path.GetFileNameWithoutExtension(filePath);
                if (!fileName.StartsWith(filePrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (int.TryParse(fileName.Substring(filePrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var take))
                {
                    usedTakes.Add(take);
                }
            }
        }

        var rawFolderPath = ToAbsolutePath(rawFolder);
        if (Directory.Exists(rawFolderPath))
        {
            var rawPrefix = identifier + "_raw_";
            var ignoredRawPath = lineToIgnore == null ? null : ToAbsolutePath(lineToIgnore.sourceAssetPath);
            foreach (var filePath in Directory.EnumerateFiles(rawFolderPath, "*.wav", SearchOption.TopDirectoryOnly))
            {
                if (!string.IsNullOrEmpty(ignoredRawPath) && string.Equals(filePath, ignoredRawPath, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var fileName = Path.GetFileNameWithoutExtension(filePath);
                if (!fileName.StartsWith(rawPrefix, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (int.TryParse(fileName.Substring(rawPrefix.Length), NumberStyles.None, CultureInfo.InvariantCulture, out var take))
                {
                    usedTakes.Add(take);
                }
            }
        }

        return usedTakes;
    }

    private static void DrawPathField(string label, ref string value, string buttonLabel, string extension)
    {
        using (new EditorGUILayout.HorizontalScope())
        {
            value = EditorGUILayout.TextField(label, value);
            if (GUILayout.Button(buttonLabel, GUILayout.Width(118)))
            {
                var chosenPath = EditorUtility.OpenFilePanel(buttonLabel, string.IsNullOrEmpty(value) ? Application.dataPath : Path.GetDirectoryName(value), extension);
                if (!string.IsNullOrEmpty(chosenPath))
                {
                    value = chosenPath;
                }
            }
        }
    }

    private static (int exitCode, string standardOutput, string standardError) RunProcess(string executable, string arguments, bool waitForExit)
    {
        executable = ResolveExecutable(executable);
        using var process = new Process
        {
            StartInfo = new ProcessStartInfo
            {
                FileName = executable,
                Arguments = arguments,
                CreateNoWindow = true,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };

        try
        {
            process.Start();
        }
        catch (Exception exception)
        {
            throw new InvalidOperationException($"Could not start {executable}. Check the configured executable path. {exception.Message}");
        }

        var standardOutput = process.StandardOutput.ReadToEnd();
        var standardError = process.StandardError.ReadToEnd();
        if (waitForExit)
        {
            process.WaitForExit();
        }

        return (process.ExitCode, standardOutput, standardError);
    }

    private void SetRadioPreset()
    {
        noiseSuppressionEnabled = true;
        noiseReductionDb = 8f;
        deEssAmount = 0.3f;
        deEssFocus = 0.5f;
        trimSilenceEnabled = false;
        silenceThresholdDb = -60f;
        silencePaddingMs = 60;
        silenceEndDurationMs = 1500;
        pitchSemitones = 1.5f;
        highPassHz = 85f;
        lowPassHz = 6500f;
        lowMidBodyGainDb = 2f;
        compressorThresholdDb = -18f;
        compressorRatio = 3f;
        syntheticCarrierHz = 80f;
        syntheticCarrierDepth = 0.65f;
        bitCrusherMix = 0.35f;
        bitCrusherBits = 9;
        bitCrusherSamples = 1;
        spectralShiftHz = 80f;
        paReflectionMs = 65f;
        paReflectionGain = 0.12f;
        outputGainDb = -1f;
    }

    private void SetExtremeSyntheticPreset()
    {
        noiseSuppressionEnabled = true;
        noiseReductionDb = 6f;
        deEssAmount = 0.45f;
        deEssFocus = 0.55f;
        trimSilenceEnabled = false;
        pitchSemitones = 1f;
        highPassHz = 250f;
        lowPassHz = 4300f;
        lowMidBodyGainDb = 0f;
        compressorThresholdDb = -26f;
        compressorRatio = 6f;
        syntheticCarrierHz = 140f;
        syntheticCarrierDepth = 0.9f;
        bitCrusherMix = 0.7f;
        bitCrusherBits = 3;
        bitCrusherSamples = 12;
        spectralShiftHz = 160f;
        paReflectionMs = 45f;
        paReflectionGain = 0.25f;
        outputGainDb = 5f;
    }

    private static AnnouncementVoicePipelineSettings LoadOrCreateSettings()
    {
        var existingSettings = AssetDatabase.LoadAssetAtPath<AnnouncementVoicePipelineSettings>(SettingsAssetPath);
        if (existingSettings != null)
        {
            return existingSettings;
        }

        EnsureAssetFolder("Assets/Settings");
        var newSettings = CreateInstance<AnnouncementVoicePipelineSettings>();
        AssetDatabase.CreateAsset(newSettings, SettingsAssetPath);
        AssetDatabase.SaveAssets();
        return newSettings;
    }

    private void LoadSettings()
    {
        if (string.Equals(settings.outputFolder, LegacyOutputFolder, StringComparison.OrdinalIgnoreCase))
        {
            settings.outputFolder = DefaultOutputFolder;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (string.IsNullOrWhiteSpace(settings.rawFolder))
        {
            settings.rawFolder = DefaultRawFolder;
        }

        if (string.IsNullOrWhiteSpace(settings.announcementLibraryFolder))
        {
            settings.announcementLibraryFolder = DefaultAnnouncementLibraryFolder;
        }

        if (string.IsNullOrWhiteSpace(settings.addressablesGroupName))
        {
            // This is a one-time migration from settings assets created before Addressables support was added.
            settings.addConvertedToAddressables = true;
            settings.addressablesGroupName = "Announcements";
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.silenceEndDurationMs <= 0)
        {
            settings.silenceEndDurationMs = 700;
            settings.lowMidBodyGainDb = 2f;
            // Preserve intentional tuning, but soften the older default that made the preset sound thin.
            if (Mathf.Approximately(settings.highPassHz, 130f))
            {
                settings.highPassHz = 85f;
            }

            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.silenceTrimSafetyVersion < 1)
        {
            // The earlier implementation could remove speech from quiet recordings. Start from a lossless
            // default; edge trimming remains available as an explicit, conservative opt-in.
            settings.trimSilenceEnabled = false;
            settings.silenceThresholdDb = -60f;
            settings.silenceEndDurationMs = 1500;
            settings.noiseReductionDb = Mathf.Min(settings.noiseReductionDb, 8f);
            settings.silenceTrimSafetyVersion = 1;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.voiceTimbreVersion < 1)
        {
            // The original +3.5 semitone default was too conspicuously pitched. Keep the treatment
            // recognizable but let the deterministic PA effects carry the robotic character.
            if (Mathf.Approximately(settings.pitchSemitones, 3.5f))
            {
                settings.pitchSemitones = 1.5f;
            }

            settings.voiceTimbreVersion = 1;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.syntheticCharacterVersion < 1)
        {
            settings.syntheticCarrierHz = 80f;
            settings.syntheticCarrierDepth = 0.65f;
            settings.bitCrusherMix = 0.35f;
            settings.bitCrusherBits = 9;
            settings.bitCrusherSamples = 1;
            settings.syntheticCharacterVersion = 1;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.syntheticCharacterVersion < 2)
        {
            // The requested default should clearly depart from the source voice. This is intentionally
            // destructive but remains a fixed local DSP chain that users can soften with the sliders.
            settings.noiseReductionDb = 6f;
            settings.trimSilenceEnabled = false;
            settings.pitchSemitones = 1f;
            settings.highPassHz = 250f;
            settings.lowPassHz = 4300f;
            settings.lowMidBodyGainDb = 0f;
            settings.compressorThresholdDb = -26f;
            settings.compressorRatio = 6f;
            settings.syntheticCarrierHz = 140f;
            settings.syntheticCarrierDepth = 0.9f;
            settings.bitCrusherMix = 0.7f;
            settings.bitCrusherBits = 3;
            settings.bitCrusherSamples = 12;
            settings.spectralShiftHz = 160f;
            settings.paReflectionMs = 45f;
            settings.paReflectionGain = 0.25f;
            settings.outputGainDb = 5f;
            settings.syntheticCharacterVersion = 3;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        if (settings.syntheticCharacterVersion < 3)
        {
            settings.spectralShiftHz = 160f;
            settings.outputGainDb = 5f;
            settings.syntheticCharacterVersion = 3;
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        var updatedWhisperPaths = false;
        if (!File.Exists(ResolveLocalPath(settings.whisperPath)) && File.Exists(ToAbsolutePath(ProjectWhisperExecutablePath)))
        {
            settings.whisperPath = ProjectWhisperExecutablePath;
            updatedWhisperPaths = true;
        }

        if (!File.Exists(ResolveLocalPath(settings.whisperModelPath)) && File.Exists(ToAbsolutePath(ProjectWhisperModelPath)))
        {
            settings.whisperModelPath = ProjectWhisperModelPath;
            updatedWhisperPaths = true;
        }

        if (updatedWhisperPaths)
        {
            EditorUtility.SetDirty(settings);
            AssetDatabase.SaveAssetIfDirty(settings);
        }

        ffmpegPath = settings.ffmpegPath;
        whisperPath = settings.whisperPath;
        whisperModelPath = settings.whisperModelPath;
        outputFolder = settings.outputFolder;
        rawFolder = settings.rawFolder;
        announcementLibraryFolder = settings.announcementLibraryFolder;
        selectedPreset = settings.selectedPreset;
        robotVoiceEnabled = settings.robotVoiceEnabled;
        robotPitchHz = settings.robotPitchHz;
        robotFormantShift = settings.robotFormantShift;
        robotMetalAmount = settings.robotMetalAmount;
        pitchSemitones = settings.pitchSemitones;
        highPassHz = settings.highPassHz;
        lowPassHz = settings.lowPassHz;
        compressorThresholdDb = settings.compressorThresholdDb;
        compressorRatio = settings.compressorRatio;
        tremoloHz = settings.tremoloHz;
        tremoloDepth = settings.tremoloDepth;
        syntheticCarrierHz = settings.syntheticCarrierHz;
        syntheticCarrierDepth = settings.syntheticCarrierDepth;
        bitCrusherMix = settings.bitCrusherMix;
        bitCrusherBits = settings.bitCrusherBits;
        bitCrusherSamples = settings.bitCrusherSamples;
        spectralShiftHz = settings.spectralShiftHz;
        paReflectionMs = settings.paReflectionMs;
        paReflectionGain = settings.paReflectionGain;
        outputGainDb = settings.outputGainDb;
        noiseSuppressionEnabled = settings.noiseSuppressionEnabled;
        noiseReductionDb = settings.noiseReductionDb;
        deEssAmount = settings.deEssAmount;
        deEssFocus = settings.deEssFocus;
        trimSilenceEnabled = settings.trimSilenceEnabled;
        silenceThresholdDb = settings.silenceThresholdDb;
        silencePaddingMs = settings.silencePaddingMs;
        silenceEndDurationMs = settings.silenceEndDurationMs;
        lowMidBodyGainDb = settings.lowMidBodyGainDb;
        recordingDevice = settings.recordingDevice;
        recordingIdentifier = settings.recordingIdentifier;
        recordingTake = settings.recordingTake;
        recordingMaxSeconds = settings.recordingMaxSeconds;
        addConvertedToAddressables = settings.addConvertedToAddressables;
        addressablesGroupName = settings.addressablesGroupName;
    }

    private void SaveSettings()
    {
        if (settings == null)
        {
            return;
        }

        settings.ffmpegPath = ffmpegPath;
        settings.whisperPath = whisperPath;
        settings.whisperModelPath = whisperModelPath;
        settings.outputFolder = outputFolder;
        settings.rawFolder = rawFolder;
        settings.announcementLibraryFolder = announcementLibraryFolder;
        settings.selectedPreset = selectedPreset;
        settings.robotVoiceEnabled = robotVoiceEnabled;
        settings.robotPitchHz = robotPitchHz;
        settings.robotFormantShift = robotFormantShift;
        settings.robotMetalAmount = robotMetalAmount;
        settings.pitchSemitones = pitchSemitones;
        settings.highPassHz = highPassHz;
        settings.lowPassHz = lowPassHz;
        settings.compressorThresholdDb = compressorThresholdDb;
        settings.compressorRatio = compressorRatio;
        settings.tremoloHz = tremoloHz;
        settings.tremoloDepth = tremoloDepth;
        settings.syntheticCarrierHz = syntheticCarrierHz;
        settings.syntheticCarrierDepth = syntheticCarrierDepth;
        settings.bitCrusherMix = bitCrusherMix;
        settings.bitCrusherBits = bitCrusherBits;
        settings.bitCrusherSamples = bitCrusherSamples;
        settings.spectralShiftHz = spectralShiftHz;
        settings.paReflectionMs = paReflectionMs;
        settings.paReflectionGain = paReflectionGain;
        settings.outputGainDb = outputGainDb;
        settings.noiseSuppressionEnabled = noiseSuppressionEnabled;
        settings.noiseReductionDb = noiseReductionDb;
        settings.deEssAmount = deEssAmount;
        settings.deEssFocus = deEssFocus;
        settings.trimSilenceEnabled = trimSilenceEnabled;
        settings.silenceThresholdDb = silenceThresholdDb;
        settings.silencePaddingMs = silencePaddingMs;
        settings.silenceEndDurationMs = silenceEndDurationMs;
        settings.lowMidBodyGainDb = lowMidBodyGainDb;
        settings.recordingDevice = recordingDevice;
        settings.recordingIdentifier = recordingIdentifier;
        settings.recordingTake = recordingTake;
        settings.recordingMaxSeconds = recordingMaxSeconds;
        settings.addConvertedToAddressables = addConvertedToAddressables;
        settings.addressablesGroupName = addressablesGroupName;
        EditorUtility.SetDirty(settings);
        AssetDatabase.SaveAssetIfDirty(settings);
    }

    private static string MakeIdentifier(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "Announcement";
        }

        var builder = new StringBuilder(value.Length);
        foreach (var character in value)
        {
            if (char.IsLetterOrDigit(character))
            {
                builder.Append(character);
            }
        }

        return builder.Length == 0 ? "Announcement" : builder.ToString();
    }

    private static string FormatFloat(float value)
    {
        return value.ToString("0.####", CultureInfo.InvariantCulture);
    }

    private static string Quote(string value)
    {
        return "\"" + value.Replace("\"", "\\\"") + "\"";
    }

    private static bool IsExecutableAvailable(string executable)
    {
        try
        {
            ResolveExecutable(executable);
            return true;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
    }

    private static string ResolveExecutable(string executable)
    {
        executable = ExpandEnvironmentPath(executable);
        if (string.IsNullOrWhiteSpace(executable))
        {
            throw new InvalidOperationException("No executable was configured.");
        }

        if (Path.IsPathRooted(executable) || executable.Contains(Path.DirectorySeparatorChar) || executable.Contains(Path.AltDirectorySeparatorChar))
        {
            executable = ResolveLocalPath(executable);
            if (!File.Exists(executable))
            {
                throw new InvalidOperationException($"The configured executable does not exist: {executable}");
            }

            return executable;
        }

        var pathEntries = (Environment.GetEnvironmentVariable("PATH") ?? string.Empty).Split(Path.PathSeparator);
        var extensions = Path.HasExtension(executable) ? new[] { string.Empty } : new[] { ".exe", ".cmd", ".bat", string.Empty };
        foreach (var pathEntry in pathEntries)
        {
            foreach (var extension in extensions)
            {
                var candidate = Path.Combine(pathEntry, executable + extension);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        throw new InvalidOperationException($"Could not find '{executable}' on PATH.");
    }

    private static string ExpandEnvironmentPath(string value)
    {
        return string.IsNullOrWhiteSpace(value) ? string.Empty : Environment.ExpandEnvironmentVariables(value);
    }

    private static string ResolveLocalPath(string path)
    {
        var expandedPath = ExpandEnvironmentPath(path);
        return string.IsNullOrWhiteSpace(expandedPath) || Path.IsPathRooted(expandedPath)
            ? expandedPath
            : ToAbsolutePath(expandedPath);
    }

    private static string ToAbsolutePath(string path)
    {
        if (Path.IsPathRooted(path))
        {
            return Path.GetFullPath(path);
        }

        var projectPath = Directory.GetParent(Application.dataPath)!.FullName;
        return Path.GetFullPath(Path.Combine(projectPath, path));
    }

    private static string ToAssetPath(string absolutePath)
    {
        if (string.IsNullOrWhiteSpace(absolutePath))
        {
            return null;
        }

        var normalizedAssetsPath = Path.GetFullPath(Application.dataPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var normalizedTargetPath = Path.GetFullPath(absolutePath);
        if (!normalizedTargetPath.StartsWith(normalizedAssetsPath, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return "Assets/" + normalizedTargetPath.Substring(normalizedAssetsPath.Length).Replace('\\', '/');
    }

    private static void EnsureAssetFolder(string assetFolder)
    {
        assetFolder = assetFolder?.Replace('\\', '/').TrimEnd('/');
        if (string.IsNullOrWhiteSpace(assetFolder) || !assetFolder.StartsWith("Assets", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Announcement asset folders must be inside the project's Assets folder.", nameof(assetFolder));
        }

        if (string.Equals(assetFolder, "Assets", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        var segments = assetFolder.Split('/');
        if (!string.Equals(segments[0], "Assets", StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException("Announcement asset folders must begin with Assets/.", nameof(assetFolder));
        }

        var parentFolder = "Assets";
        for (var index = 1; index < segments.Length; index++)
        {
            var segment = segments[index];
            if (string.IsNullOrWhiteSpace(segment))
            {
                continue;
            }

            var childFolder = parentFolder + "/" + segment;
            if (!AssetDatabase.IsValidFolder(childFolder))
            {
                // A previous version of this tool could have made this directory outside Unity's asset API.
                // Import it first, then create it through Unity only if it still has no folder asset/GUID.
                if (Directory.Exists(ToAbsolutePath(childFolder)))
                {
                    AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
                }

                if (!AssetDatabase.IsValidFolder(childFolder))
                {
                    var guid = AssetDatabase.CreateFolder(parentFolder, segment);
                    if (string.IsNullOrWhiteSpace(guid) || !AssetDatabase.IsValidFolder(childFolder))
                    {
                        throw new InvalidOperationException("Unity could not create the asset folder " + childFolder + ".");
                    }
                }
            }

            parentFolder = childFolder;
        }
    }
}
