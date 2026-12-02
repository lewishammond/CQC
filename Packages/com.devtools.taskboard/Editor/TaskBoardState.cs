using UnityEditor;

namespace DevTools.TaskBoard {
    /// <summary>Editor-session state shared by the window, poller and capture tools (no static fields).</summary>
    sealed class TaskBoardState : ScriptableSingleton<TaskBoardState> {
        public double nextPollTime;
        public int changeVersion;

        /// <summary>Task id the current gameplay recording belongs to (empty when not recording).</summary>
        public string recordingTaskId = "";

        public string recordingPath = "";

#if TASKBOARD_RECORDER
        [System.NonSerialized] public UnityEditor.Recorder.RecorderController recorder;
#endif

        public void NotifyChanged() => changeVersion++;
    }
}
