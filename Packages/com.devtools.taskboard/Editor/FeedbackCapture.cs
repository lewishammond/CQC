using System;
using System.Globalization;
using System.IO;
using UnityEditor;
using UnityEngine;
#if TASKBOARD_RECORDER
using UnityEditor.Recorder;
using UnityEditor.Recorder.Encoder;
using UnityEditor.Recorder.Input;
#endif

namespace DevTools.TaskBoard {
    /// <summary>Captures screenshots, editor windows and gameplay video into a task's media folder.</summary>
    public static class FeedbackCapture {
        public static string NewMediaPath(string taskId, string prefix, string extension) {
            string dir = TaskPaths.MediaDir(taskId);
            Directory.CreateDirectory(dir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            return Path.Combine(dir, $"{prefix}-{stamp}.{extension}");
        }

        /// <summary>Copies an external file (drag and drop, file picker) into the task's media folder.</summary>
        public static string ImportFile(string taskId, string sourcePath) {
            string dir = TaskPaths.MediaDir(taskId);
            Directory.CreateDirectory(dir);
            string full = Path.GetFullPath(sourcePath);
            if (full.StartsWith(Path.GetFullPath(dir), StringComparison.OrdinalIgnoreCase)) return full;
            string target = Path.Combine(dir, Path.GetFileName(full));
            if (File.Exists(target)) {
                target = Path.Combine(dir, $"{Path.GetFileNameWithoutExtension(full)}-{DateTime.Now:HHmmss}{Path.GetExtension(full)}");
            }
            File.Copy(full, target);
            return target;
        }

        /// <summary>Screenshot of the Game view in Play Mode (includes post-processing/HDR). The file appears at end of frame.</summary>
        public static string CaptureGameView(string taskId) {
            if (!EditorApplication.isPlaying) return null;
            string path = NewMediaPath(taskId, "screenshot", "png");
            ScreenCapture.CaptureScreenshot(path);
            return path;
        }

        /// <summary>Grabs the pixels of an open editor window (Scene, Inspector, a tool window, the Game view outside Play Mode…).</summary>
        public static string CaptureWindow(string taskId, EditorWindow window) {
            if (window == null) return null;
            window.Focus();
            window.Repaint();
            float scale = EditorGUIUtility.pixelsPerPoint;
            Rect rect = window.position;
            int width = Mathf.RoundToInt(rect.width * scale);
            int height = Mathf.RoundToInt(rect.height * scale);
            if (width <= 0 || height <= 0) return null;
            Color[] pixels = UnityEditorInternal.InternalEditorUtility.ReadScreenPixel(rect.position * scale, width, height);
            var texture = new Texture2D(width, height, TextureFormat.RGB24, false);
            try {
                texture.SetPixels(pixels);
                texture.Apply();
                string path = NewMediaPath(taskId, "window", "png");
                File.WriteAllBytes(path, texture.EncodeToPNG());
                return path;
            } finally {
                UnityEngine.Object.DestroyImmediate(texture);
            }
        }

        public static bool RecorderAvailable {
            get {
#if TASKBOARD_RECORDER
                return true;
#else
                return false;
#endif
            }
        }

        public static bool IsRecording => TaskBoardState.instance.recordingTaskId.Length > 0;

        /// <summary>Starts an MP4 recording of the Game view. Only works in Play Mode.</summary>
        public static bool StartRecording(string taskId) {
#if TASKBOARD_RECORDER
            if (!EditorApplication.isPlaying || IsRecording) return false;
            string path = NewMediaPath(taskId, "gameplay", "mp4");

            var controllerSettings = ScriptableObject.CreateInstance<RecorderControllerSettings>();
            var movie = ScriptableObject.CreateInstance<MovieRecorderSettings>();
            movie.name = "Task Board gameplay";
            movie.Enabled = true;
            movie.EncoderSettings = new CoreEncoderSettings {
                Codec = CoreEncoderSettings.OutputCodec.MP4,
                EncodingQuality = CoreEncoderSettings.VideoEncodingQuality.High
            };
            movie.ImageInputSettings = new GameViewInputSettings();
            movie.AudioInputSettings.PreserveAudio = true;
            movie.OutputFile = Path.ChangeExtension(path, null);
            controllerSettings.AddRecorderSettings(movie);
            controllerSettings.SetRecordModeToManual();
            controllerSettings.FrameRate = 60f;

            var controller = new RecorderController(controllerSettings);
            controller.PrepareRecording();
            if (!controller.StartRecording()) return false;

            TaskBoardState state = TaskBoardState.instance;
            state.recorder = controller;
            state.recordingTaskId = taskId;
            state.recordingPath = path;
            return true;
#else
            return false;
#endif
        }

        /// <summary>Stops the recording and returns the video path (null if nothing was recording).</summary>
        public static string StopRecording() {
            TaskBoardState state = TaskBoardState.instance;
            if (!IsRecording) return null;
            string path = state.recordingPath;
#if TASKBOARD_RECORDER
            if (state.recorder != null && state.recorder.IsRecording()) state.recorder.StopRecording();
            state.recorder = null;
#endif
            state.recordingTaskId = "";
            state.recordingPath = "";
            return path;
        }
    }
}
