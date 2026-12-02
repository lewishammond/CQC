using System;
using System.IO;
using UnityEngine;

namespace DevTools.TaskBoard {
    /// <summary>Per-project settings, committed with the tasks at <c>Tasks/taskboard.json</c>.</summary>
    [Serializable]
    public sealed class TaskBoardConfig {
        public const string FileName = "taskboard.json";

        [Tooltip("Task id prefix, e.g. T gives T-0001.")]
        public string idPrefix = "T";

        [Tooltip("Default for tasks that don't choose: run Claude on its own branch in a git worktree. Off = run in the main checkout on the current branch.")]
        public bool useWorktrees;

        [Tooltip("Folder for task worktrees, relative to the git repository root. {repo} = repository folder name.")]
        public string worktreeRoot = "../{repo}-tasks";

        [Tooltip("Run 'git lfs pull' in a fresh worktree so LFS assets are real files, not pointers.")]
        public bool lfsPullOnCreate = true;

        [Tooltip("Claude Code --permission-mode for task sessions (blank = your normal settings).")]
        public string permissionMode = "";

        [Tooltip("Extra command-line arguments passed to claude.")]
        public string extraClaudeArgs = "";

        [Tooltip("Extra instructions added to every task brief for this project.")]
        public string extraPrompt = "";

        public static TaskBoardConfig Load(string tasksDir) {
            string path = Path.Combine(tasksDir, FileName);
            if (!File.Exists(path)) return new TaskBoardConfig();
            try {
                return JsonUtility.FromJson<TaskBoardConfig>(File.ReadAllText(path)) ?? new TaskBoardConfig();
            } catch (ArgumentException exception) {
                Debug.LogWarning($"Task Board: could not read {path}: {exception.Message}");
                return new TaskBoardConfig();
            }
        }

        public void Save(string tasksDir) {
            Directory.CreateDirectory(tasksDir);
            File.WriteAllText(Path.Combine(tasksDir, FileName), JsonUtility.ToJson(this, true));
        }
    }

    /// <summary>Machine-local settings, kept in <c>UserSettings/TaskBoard.json</c> (not committed).</summary>
    [Serializable]
    public sealed class TaskBoardUserSettings {
        [Tooltip("Claude Code executable (on PATH, or a full path).")]
        public string claudePath = "claude";

        [Tooltip("Your name in feedback entries.")]
        public string displayName = "me";

        static string FilePath => Path.Combine(TaskPaths.ProjectRoot, "UserSettings", "TaskBoard.json");

        public static TaskBoardUserSettings Load() {
            if (!File.Exists(FilePath)) return new TaskBoardUserSettings();
            try {
                return JsonUtility.FromJson<TaskBoardUserSettings>(File.ReadAllText(FilePath)) ?? new TaskBoardUserSettings();
            } catch (ArgumentException) {
                return new TaskBoardUserSettings();
            }
        }

        public void Save() {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            File.WriteAllText(FilePath, JsonUtility.ToJson(this, true));
        }
    }

    /// <summary>Well-known locations. Everything lives under the Unity project root.</summary>
    public static class TaskPaths {
        public const string TasksFolder = "Tasks";
        public const string MediaFolder = ".media";

        public static string ProjectRoot => Path.GetFullPath(Path.Combine(Application.dataPath, ".."));
        public static string TasksDir => Path.Combine(ProjectRoot, TasksFolder);
        public static string MediaDir(string taskId) => Path.Combine(TasksDir, MediaFolder, taskId);

        /// <summary>Project-relative, forward-slash path used inside task files.</summary>
        public static string ToProjectRelative(string absolutePath) {
            string root = ProjectRoot.Replace('\\', '/').TrimEnd('/') + "/";
            string full = Path.GetFullPath(absolutePath).Replace('\\', '/');
            return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full.Substring(root.Length) : full;
        }

        public static string ToAbsolute(string projectRelative) {
            return Path.IsPathRooted(projectRelative)
                ? projectRelative
                : Path.GetFullPath(Path.Combine(ProjectRoot, projectRelative));
        }
    }
}
