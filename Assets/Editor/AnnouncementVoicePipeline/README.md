# Announcement Voice Pipeline

Open **Tools > Audio > Announcement Voice Pipeline** in Unity.

Use **Create preset asset** to save a reusable ScriptableObject preset. The window can apply a selected preset or save its current state back to one. Presets hold the local tool paths, raw/staging/published folders, Addressables group, recording defaults, and every cleanup and DSP control, so different announcement styles can use separate library layouts without changing code.

1. Select a microphone, give the line an ID, and press **Record from selected microphone**. The live timer stops the capture at the selected maximum length.
2. Press **Stop, save & transcribe**. The raw 48 kHz WAV is saved under `Assets/Audio/AnnouncementPipeline/Raw`, then local whisper.cpp can fill in the transcript and suggest a line ID. Raw, staged, and published files determine the next take automatically.
3. Set the take's **Keep range** to choose its exact start and end. Pauses inside that range are always preserved; no silence is trimmed automatically.
4. Press **Preview** to process the WAV into `Assets/Audio/AnnouncementPipeline/Staging` and listen to it. Press **Save** only after you approve it; this publishes a direct clip to the final library. Press **Trash** to discard an unfinished raw recording and preview.

The window keeps exactly one unfinished draft at a time. Record or add a WAV, then Preview, Save, or Trash it before starting another recording. Saving clears the draft card; published audio is managed from the Project window and through **Create containers**, rather than retained in a long editor list.

Published clips are registered in the `Announcements` Addressables group (changeable in **Local tools and output**). A title with one take is addressed directly, for example `Announcements/CaptureTheFlag_0`. Containers are never created during Record, Preview, Done, or Trash.

Press **Create containers** to explicitly build or refresh Unity's built-in Audio Random Containers. A title with two or more published takes then gets a container at the stable address `Announcements/CaptureTheFlag`; individual recordings are intentionally not Addressable entries in that case. This action organizes the final library as follows:

```text
Assets/Audio/Announcements/
  CaptureTheFlag_0.wav                    # One take: direct AudioClip Addressable
  BlueTeam/
    Random Recordings/
      BlueTeam_0.wav
      BlueTeam_1.wav
  Random Audio Containers/
    BlueTeam.asset                         # Two+ takes: Audio Random Container Addressable
```

If a random title is reduced to one take with **Trash take**, press **Create containers** when you want to collapse it back into a direct AudioClip. The same button safely re-evaluates published audio after manually adding, moving, or deleting files while the window was closed.

## Reprocessing an existing library

After changing the DSP settings, press **Reprocess all raw clips**. It scans `Assets/Audio/AnnouncementPipeline/Raw` for recordings named `<LineId>_raw_<Take>.wav`, renders each through the current filter settings, and overwrites its matching published `<LineId>_<Take>.wav` in place. This preserves the final clip's Unity GUID, `.meta` file, Addressables entry, and any reference held by an Audio Random Container. Raw files that do not have a matching published clip are reported and skipped.

Use **Trash take** to send the raw recording and converted output to the system trash. Any Addressables entry for the converted output is removed first.

Settings—including the selected microphone, filter values, tool commands, and output folder—are saved in `Assets/Settings/AnnouncementVoicePipelineSettings.asset` and survive Editor restarts.

The processing is a fixed, editable DSP chain: manual per-take range trim, FFT noise suppression, de-essing, duration-preserving pitch shift, high/low-pass filtering, compressor, tremolo, bit crushing with optional sample-rate reduction, short PA reflection, and output gain. Final clips are forced mono, Vorbis-compressed, decompressed on load, preloaded, and kept at their 48 kHz sample rate so brief announcements play immediately without downsampling artifacts. It is tuned for a bright, authoritative, mechanical arena-announcer character; it does not reproduce a specific performer. It contains no generated speech, voice cloning, or cloud processing.

## Optional local transcription

The tool calls local `whisper.cpp` automatically after saving a microphone capture, or via **Transcribe selected** for an imported WAV. It writes a temporary local text file, reads the transcript to suggest the line ID, then deletes that temporary text file. This is metadata assistance only: it never modifies the recording or produces a replacement voice. Each line has a **Use automatic transcribed title** toggle: turn it off to keep a manual Line ID and take number while retaining the transcript for reference; **Apply transcript** explicitly accepts the current transcript as the generated ID.

Use the optional transcription only if local ASR is acceptable for filenames. For an entirely model-free process, leave whisper.cpp unconfigured and type the line ID yourself.
