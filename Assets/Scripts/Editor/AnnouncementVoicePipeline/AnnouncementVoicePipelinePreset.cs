using UnityEngine;

/// <summary>A reusable local configuration for the Announcement Voice Pipeline editor window.</summary>
[CreateAssetMenu(fileName = "Announcement Voice Preset", menuName = "CQC/Audio/Announcement Voice Preset", order = -879)]
public sealed class AnnouncementVoicePipelinePreset : ScriptableObject
{
    [Header("Tools and folders")]
    public string ffmpegPath = "ffmpeg";
    public string whisperPath = "%CQC_WHISPER_CLI%";
    public string whisperModelPath = "%CQC_WHISPER_MODEL%";
    public string rawFolder = "Assets/Audio/AnnouncementPipeline/Raw";
    public string outputFolder = "Assets/Audio/AnnouncementPipeline/Staging";
    public string announcementLibraryFolder = "Assets/Audio/Announcements";
    public bool addConvertedToAddressables = true;
    public string addressablesGroupName = "Announcements";

    [Header("Recording")]
    public string recordingDevice = "";
    public string recordingIdentifier = "Announcement";
    public int recordingTake;
    public int recordingMaxSeconds = 8;

    [Header("Cleanup")]
    public bool noiseSuppressionEnabled = true;
    public float noiseReductionDb = 12f;
    public float deEssAmount = 0.35f;
    public float deEssFocus = 0.5f;
    public bool trimSilenceEnabled;
    public float silenceThresholdDb = -60f;
    public int silencePaddingMs = 60;
    public int silenceEndDurationMs = 1500;

    [Header("Voice and synthetic texture")]
    public bool robotVoiceEnabled = true;
    public float robotPitchHz = 90f;
    public float robotFormantShift = 1.09f;
    public float robotMetalAmount = 0.7f;
    public float pitchSemitones = 1.5f;
    public float highPassHz = 85f;
    public float lowPassHz = 6500f;
    public float lowMidBodyGainDb = 2f;
    public float compressorThresholdDb = -18f;
    public float compressorRatio = 3f;
    public float tremoloHz = 60f;
    public float tremoloDepth = 0.15f;
    public float syntheticCarrierHz = 80f;
    public float syntheticCarrierDepth = 0.65f;
    public float bitCrusherMix = 0.35f;
    public int bitCrusherBits = 9;
    public int bitCrusherSamples = 1;
    public float spectralShiftHz = 80f;
    public float paReflectionMs = 65f;
    public float paReflectionGain = 0.12f;
    public float outputGainDb = -1f;
}
