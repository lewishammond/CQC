using UnityEngine;

/// <summary>Project-local settings for the editor-only announcement recording workflow.</summary>
public sealed class AnnouncementVoicePipelineSettings : ScriptableObject
{
    public string ffmpegPath = "ffmpeg";
    public string whisperPath = "%CQC_WHISPER_CLI%";
    public string whisperModelPath = "%CQC_WHISPER_MODEL%";
    public string rawFolder = "Assets/Audio/AnnouncementPipeline/Raw";
    public string outputFolder = "Assets/Audio/AnnouncementPipeline/Staging";
    public string announcementLibraryFolder = "Assets/Audio/Announcements";
    public AnnouncementVoicePipelinePreset selectedPreset;
    public bool robotVoiceEnabled = true;
    public float robotPitchHz = 90f;
    public float robotFormantShift = 1.09f;
    public float robotMetalAmount = 0.7f;
    public float pitchSemitones = 3.5f;
    public float highPassHz = 130f;
    public float lowPassHz = 6500f;
    public float compressorThresholdDb = -18f;
    public float compressorRatio = 3f;
    public float tremoloHz = 30f;
    public float tremoloDepth = 0.15f;
    public float paReflectionMs = 65f;
    public float paReflectionGain = 0.12f;
    public float outputGainDb = -1f;
    public bool noiseSuppressionEnabled = true;
    public float noiseReductionDb = 12f;
    public float deEssAmount = 0.35f;
    public float deEssFocus = 0.5f;
    public bool trimSilenceEnabled = true;
    public float silenceThresholdDb = -45f;
    public int silencePaddingMs = 60;
    public int silenceEndDurationMs = 700;
    public float lowMidBodyGainDb = 2f;
    public int silenceTrimSafetyVersion;
    public int voiceTimbreVersion;
    public float syntheticCarrierHz = 80f;
    public float syntheticCarrierDepth = 0.65f;
    public float bitCrusherMix = 0.35f;
    public int bitCrusherBits = 9;
    public int bitCrusherSamples = 1;
    public float spectralShiftHz = 160f;
    public int syntheticCharacterVersion;
    public string recordingDevice = string.Empty;
    public string recordingIdentifier = "Announcement";
    public int recordingTake;
    public int recordingMaxSeconds = 8;
    public bool addConvertedToAddressables = true;
    public string addressablesGroupName = "Announcements";
}
