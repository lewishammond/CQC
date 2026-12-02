using System;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace DevTools.TaskBoard {
    /// <summary>State of a task's Claude session, kept in <c>Tasks/.media/&lt;id&gt;/run.json</c> (git-ignored).</summary>
    [Serializable]
    public sealed class RunRecord {
        public const string FileName = "run.json";

        public int pid;
        public string mode;
        public string sessionId;
        public string worktree;
        public string workingDirectory;
        public string exitFile;
        public string briefFile;
        public string startedUtc;
        public bool finished;

        public static RunRecord Load(string taskId) {
            string path = Path.Combine(TaskPaths.MediaDir(taskId), FileName);
            if (!File.Exists(path)) return null;
            try {
                return JsonUtility.FromJson<RunRecord>(File.ReadAllText(path));
            } catch (ArgumentException) {
                return null;
            }
        }

        public void Save(string taskId) {
            Directory.CreateDirectory(TaskPaths.MediaDir(taskId));
            File.WriteAllText(Path.Combine(TaskPaths.MediaDir(taskId), FileName), JsonUtility.ToJson(this, true));
        }

        /// <summary>True while the terminal session is still open.</summary>
        public bool IsActive {
            get {
                if (finished) return false;
                if (!string.IsNullOrEmpty(exitFile) && File.Exists(exitFile)) return false;
                return pid <= 0 || Shell.IsProcessAlive(pid);
            }
        }
    }

    /// <summary>
    /// Opens interactive Claude Code sessions for tasks in a terminal window, each on its own branch and
    /// git worktree, and merges the branch back when the user approves.
    /// </summary>
    public static class ClaudeRunner {
        static bool IsWindows => Application.platform == RuntimePlatform.WindowsEditor;

        /// <summary>Run id used for the player-feedback triage session's files in <c>Tasks/.media/</c>.</summary>
        public const string TriageRunId = "triage";

        /// <summary>
        /// Starts a session. <paramref name="mode"/> null re-opens the task's existing session without a new brief.
        /// </summary>
        public static bool Start(TaskRepository repository, string taskId, ClaudeMode? mode, out string error) {
            error = null;
            TaskFile task = repository.Find(taskId);
            if (task == null) {
                error = $"Task {taskId} not found.";
                return false;
            }
            RunRecord existing = RunRecord.Load(taskId);
            if (existing != null && existing.IsActive) {
                error = $"{taskId} already has an open Claude session.";
                return false;
            }

            TaskBoardConfig config = repository.Config;
            string projectRoot = TaskPaths.ProjectRoot;
            var launch = new LaunchRequest {
                RunId = taskId,
                Title = taskId + " - Claude",
                RepoRoot = projectRoot,
                WorkingDirectory = projectRoot,
                Worktree = "",
                LfsPull = config.lfsPullOnCreate
            };
            string branch = "";

            // A task keeps the choice it started with, so its session can always be resumed from the same folder.
            bool useWorktree = TaskWorkflow.UsesWorktree(task, config);
            if (useWorktree) {
                if (Shell.Git("rev-parse --show-toplevel", projectRoot, out string top) != 0) {
                    error = "This project is not in a git repository (or git is not on PATH):\n" + top;
                    return false;
                }
                launch.RepoRoot = Path.GetFullPath(top.Trim());
                branch = string.IsNullOrEmpty(task.Branch) ? "task/" + taskId : task.Branch;
                launch.Worktree = WorktreePath(config, launch.RepoRoot, taskId);
                string projectInRepo = Path.GetRelativePath(launch.RepoRoot, projectRoot);
                launch.WorkingDirectory = projectInRepo == "." ? launch.Worktree : Path.Combine(launch.Worktree, projectInRepo);
                launch.CreateWorktree = !Directory.Exists(launch.Worktree);
                bool branchExists = Shell.Git($"rev-parse --verify --quiet refs/heads/{branch}", launch.RepoRoot, out _) == 0;
                launch.WorktreeAddArgs = branchExists
                    ? $"worktree add {Shell.Quote(launch.Worktree)} {branch}"
                    : $"worktree add {Shell.Quote(launch.Worktree)} -b {branch}";
            }

            bool resume = !string.IsNullOrEmpty(task.Session);
            if (mode == null && !resume) {
                error = "This task has no Claude session yet. Use Assign to Claude or Ask for mockups.";
                return false;
            }
            launch.Resume = resume;
            launch.SessionId = resume ? task.Session : Guid.NewGuid().ToString();
            launch.Mode = mode?.ToString().ToLowerInvariant() ?? "resume";

            string mediaDir = TaskPaths.MediaDir(taskId);
            Directory.CreateDirectory(Path.Combine(mediaDir, "mockups"));

            TaskStatus runningStatus = task.Status;
            if (mode != null) {
                runningStatus = TaskWorkflow.StatusWhileRunning(mode.Value, task.Status);
                var feedback = task.GetFeedback();
                var context = new BriefContext {
                    TaskFilePath = task.Path,
                    WorkingDirectory = launch.WorkingDirectory,
                    Branch = branch,
                    ProjectRoot = projectRoot,
                    MediaDirectory = mediaDir,
                    ExtraPrompt = config.extraPrompt,
                    LatestFeedback = feedback.Count > 0 ? feedback[feedback.Count - 1] : null
                };
                TaskStatus finishedStatus = TaskWorkflow.StatusWhenClaudeFinishes(mode.Value, runningStatus);
                launch.Brief = PromptBuilder.Build(task, mode.Value, finishedStatus, context);
                launch.InitialMessageForBrief = briefPath => PromptBuilder.InitialMessage(taskId, briefPath);
            }

            if (!Launch(launch, config, out error)) return false;

            repository.Modify(taskId, file => {
                file.Session = launch.SessionId;
                file.Assignee = "claude";
                file.Worktree = useWorktree ? "yes" : "no";
                if (!string.IsNullOrEmpty(branch)) file.Branch = branch;
                if (mode != null) file.Status = runningStatus;
            });
            return true;
        }

        /// <summary>
        /// Opens an interactive session in the main checkout that turns new player feedback into tasks.
        /// <paramref name="resume"/> re-opens the previous triage conversation instead.
        /// </summary>
        public static bool StartTriage(TaskRepository tasks, PlayerFeedbackRepository feedback, bool resume, out string error) {
            RunRecord previous = RunRecord.Load(TriageRunId);
            if (previous != null && previous.IsActive) {
                error = "The triage session is already open.";
                return false;
            }
            var launch = new LaunchRequest {
                RunId = TriageRunId,
                Title = "Player feedback triage - Claude",
                RepoRoot = TaskPaths.ProjectRoot,
                WorkingDirectory = TaskPaths.ProjectRoot,
                Worktree = "",
                Mode = resume ? "resume" : "triage"
            };

            if (resume) {
                if (previous == null || string.IsNullOrEmpty(previous.sessionId)) {
                    error = "There is no earlier triage session to re-open.";
                    return false;
                }
                launch.Resume = true;
                launch.SessionId = previous.sessionId;
            } else {
                var newItems = feedback.LoadAll().FindAll(item => item.State == PlayerFeedbackState.New);
                if (newItems.Count == 0) {
                    error = "There is no new player feedback to triage.";
                    return false;
                }
                launch.SessionId = Guid.NewGuid().ToString();
                launch.Brief = PromptBuilder.BuildTriage(newItems.ConvertAll(item => item.Document.Path), tasks.Directory,
                    feedback.Directory, tasks.Config.idPrefix, TaskPaths.ProjectRoot, tasks.Config.extraPrompt);
                launch.InitialMessageForBrief = briefPath =>
                    $"Triage new player feedback into tasks. Read and follow the brief at {briefPath.Replace('\\', '/')}";
            }
            return Launch(launch, tasks.Config, out error);
        }

        sealed class LaunchRequest {
            public string RunId;
            public string Title;
            public string Mode;
            public string RepoRoot;
            public string Worktree;
            public string WorkingDirectory;
            public bool CreateWorktree;
            public string WorktreeAddArgs;
            public bool LfsPull;
            public bool Resume;
            public string SessionId;
            public string Brief;
            public Func<string, string> InitialMessageForBrief;
        }

        /// <summary>Writes the brief and launcher script, opens the terminal and records the run.</summary>
        static bool Launch(LaunchRequest request, TaskBoardConfig config, out string error) {
            error = null;
            TaskBoardUserSettings user = TaskBoardUserSettings.Load();
            string runsDir = Path.Combine(TaskPaths.MediaDir(request.RunId), "runs");
            Directory.CreateDirectory(runsDir);
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            string baseName = $"{stamp}-{request.Mode}";
            string exitFile = Path.Combine(runsDir, baseName + ".exit");

            string briefFile = null;
            string initialMessage = null;
            if (request.Brief != null) {
                briefFile = Path.Combine(runsDir, baseName + ".brief.md");
                File.WriteAllText(briefFile, request.Brief, new UTF8Encoding(false));
                initialMessage = request.InitialMessageForBrief?.Invoke(briefFile);
            }

            var claudeArgs = new StringBuilder();
            claudeArgs.Append(request.Resume ? "--resume " : "--session-id ").Append(request.SessionId);
            if (!string.IsNullOrWhiteSpace(config.permissionMode)) claudeArgs.Append(" --permission-mode ").Append(config.permissionMode.Trim());
            if (!string.IsNullOrWhiteSpace(config.extraClaudeArgs)) claudeArgs.Append(' ').Append(config.extraClaudeArgs.Trim());
            if (initialMessage != null) claudeArgs.Append(' ').Append(Shell.Quote(initialMessage));

            string script = IsWindows
                ? WindowsScript(request.Title, request.RepoRoot, request.Worktree, request.WorkingDirectory, request.CreateWorktree,
                    request.WorktreeAddArgs, request.LfsPull, user.claudePath, claudeArgs.ToString(), exitFile)
                : UnixScript(request.Title, request.RepoRoot, request.Worktree, request.WorkingDirectory, request.CreateWorktree,
                    request.WorktreeAddArgs, request.LfsPull, user.claudePath, claudeArgs.ToString(), exitFile);
            string scriptPath = Path.Combine(runsDir, baseName + (IsWindows ? ".cmd" : ".sh"));
            File.WriteAllText(scriptPath, script, new UTF8Encoding(false));

            int pid;
            try {
                pid = LaunchTerminal(scriptPath);
            } catch (Exception exception) when (exception is System.ComponentModel.Win32Exception or InvalidOperationException) {
                error = "Could not open a terminal: " + exception.Message;
                return false;
            }

            new RunRecord {
                pid = pid,
                mode = request.Mode,
                sessionId = request.SessionId,
                worktree = request.Worktree,
                workingDirectory = request.WorkingDirectory,
                exitFile = exitFile,
                briefFile = briefFile,
                startedUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture)
            }.Save(request.RunId);
            return true;
        }

        public static void Stop(string taskId) {
            RunRecord record = RunRecord.Load(taskId);
            if (record == null) return;
            Shell.KillTree(record.pid);
            record.finished = true;
            record.Save(taskId);
        }

        /// <summary>Marks sessions whose terminal has closed as finished. Returns true if anything changed.</summary>
        public static bool PollFinishedRuns(TaskRepository repository) {
            string mediaRoot = Path.Combine(repository.Directory, TaskPaths.MediaFolder);
            if (!Directory.Exists(mediaRoot)) return false;
            bool changed = false;
            foreach (string dir in Directory.GetDirectories(mediaRoot)) {
                string taskId = Path.GetFileName(dir);
                RunRecord record = RunRecord.Load(taskId);
                if (record == null || record.finished || record.IsActive) continue;
                record.finished = true;
                record.Save(taskId);
                changed = true;

                TaskFile task = repository.Find(taskId);
                if (task != null && task.Status is TaskStatus.InProgress or TaskStatus.Mockup) {
                    repository.Modify(taskId, file =>
                        file.AppendClaudeLog("Claude session closed before the task was moved on. Re-open the session to continue, or set the status by hand."));
                }
            }
            return changed;
        }

        /// <summary>Merges the task branch into the current branch, removes the worktree and marks the task done.</summary>
        public static bool ApproveAndMerge(TaskRepository repository, string taskId, out string message) {
            TaskFile task = repository.Find(taskId);
            if (task == null) {
                message = $"Task {taskId} not found.";
                return false;
            }
            RunRecord record = RunRecord.Load(taskId);
            if (record != null && record.IsActive) {
                message = "Close the Claude session first.";
                return false;
            }

            string projectRoot = TaskPaths.ProjectRoot;
            if (string.IsNullOrEmpty(task.Branch)) {
                repository.Modify(taskId, file => file.Status = TaskStatus.Done);
                message = "Marked done (no task branch to merge).";
                return true;
            }

            if (Shell.Git("rev-parse --show-toplevel", projectRoot, out string top) != 0) {
                message = top;
                return false;
            }
            string repoRoot = Path.GetFullPath(top.Trim());
            string worktree = record != null && !string.IsNullOrEmpty(record.worktree)
                ? record.worktree
                : WorktreePath(repository.Config, repoRoot, taskId);

            if (Directory.Exists(worktree)) {
                Shell.Git("status --porcelain", worktree, out string dirty);
                if (dirty.Length > 0) {
                    message = $"The worktree has uncommitted changes. Ask Claude to commit them (or commit them yourself) in:\n{worktree}\n\n{dirty}";
                    return false;
                }
            }

            string title = task.Title.Replace("\"", "'");
            if (Shell.Git($"merge --no-ff {task.Branch} -m \"Merge {taskId}: {title}\"", repoRoot, out string mergeOutput) != 0) {
                message = "Merge failed. Resolve it in git, then press Approve again (or mark done by hand).\n\n" + mergeOutput;
                return false;
            }

            var notes = new StringBuilder("Merged " + task.Branch + ".");
            if (Directory.Exists(worktree) && Shell.Git($"worktree remove --force {Shell.Quote(worktree)}", repoRoot, out string removeOutput) != 0) {
                notes.Append("\nCould not remove the worktree: ").Append(removeOutput);
            }
            if (Shell.Git($"branch -d {task.Branch}", repoRoot, out string branchOutput) != 0) {
                notes.Append("\nCould not delete the branch: ").Append(branchOutput);
            }

            repository.Modify(taskId, file => {
                file.Status = TaskStatus.Done;
                file.AppendClaudeLog(notes.ToString());
            });
            message = notes.ToString();
            return true;
        }

        public static string WorktreePath(TaskBoardConfig config, string repoRoot, string taskId) {
            string root = (config.worktreeRoot ?? "../{repo}-tasks").Replace("{repo}", Path.GetFileName(repoRoot.TrimEnd('/', '\\')));
            return Path.GetFullPath(Path.Combine(repoRoot, root, taskId));
        }

        static int LaunchTerminal(string scriptPath) {
            Process process;
            switch (Application.platform) {
                case RuntimePlatform.WindowsEditor:
                    process = Process.Start(new ProcessStartInfo("cmd.exe", $"/c \"{scriptPath}\"") { UseShellExecute = true });
                    break;
                case RuntimePlatform.OSXEditor:
                    Shell.Run("chmod", $"+x {Shell.Quote(scriptPath)}", Path.GetDirectoryName(scriptPath), out _);
                    process = Process.Start(new ProcessStartInfo("open", $"-a Terminal {Shell.Quote(scriptPath)}") { UseShellExecute = false });
                    return 0; // 'open' returns immediately; the exit file marks the end of the session.
                default:
                    Shell.Run("chmod", $"+x {Shell.Quote(scriptPath)}", Path.GetDirectoryName(scriptPath), out _);
                    process = Process.Start(new ProcessStartInfo("x-terminal-emulator", $"-e {Shell.Quote(scriptPath)}") { UseShellExecute = false });
                    break;
            }
            if (process == null) throw new InvalidOperationException("The terminal process did not start.");
            return process.Id;
        }

        static string WindowsScript(string title, string repoRoot, string worktree, string workingDirectory, bool createWorktree,
                                    string worktreeAddArgs, bool lfsPull, string claudePath, string claudeArgs, string exitFile) {
            var script = new StringBuilder();
            script.Append("@echo off\r\n");
            script.Append("title ").Append(title).Append("\r\n");
            if (createWorktree) {
                script.Append("cd /d \"").Append(repoRoot).Append("\"\r\n");
                script.Append("echo Creating worktree ").Append(worktree).Append(" ...\r\n");
                script.Append("git ").Append(worktreeAddArgs).Append("\r\n");
                script.Append("if errorlevel 1 goto fail\r\n");
                if (lfsPull) script.Append("git -C \"").Append(worktree).Append("\" lfs pull\r\n");
            }
            script.Append("cd /d \"").Append(workingDirectory).Append("\"\r\n");
            script.Append("call ").Append(QuoteIfNeeded(claudePath)).Append(' ').Append(claudeArgs.Replace("%", "%%")).Append("\r\n");
            script.Append("echo %ERRORLEVEL% > \"").Append(exitFile).Append("\"\r\n");
            script.Append("exit /b 0\r\n");
            script.Append(":fail\r\n");
            script.Append("echo 1 > \"").Append(exitFile).Append("\"\r\n");
            script.Append("pause\r\n");
            return script.ToString();
        }

        static string UnixScript(string title, string repoRoot, string worktree, string workingDirectory, bool createWorktree,
                                 string worktreeAddArgs, bool lfsPull, string claudePath, string claudeArgs, string exitFile) {
            var script = new StringBuilder();
            script.Append("#!/bin/sh\n");
            script.Append("printf '\\033]0;").Append(title).Append("\\007'\n");
            if (createWorktree) {
                script.Append("cd ").Append(Shell.Quote(repoRoot)).Append(" || exit 1\n");
                script.Append("if ! git ").Append(worktreeAddArgs).Append("; then echo 1 > ").Append(Shell.Quote(exitFile))
                      .Append("; read -r _; exit 1; fi\n");
                if (lfsPull) script.Append("git -C ").Append(Shell.Quote(worktree)).Append(" lfs pull\n");
            }
            script.Append("cd ").Append(Shell.Quote(workingDirectory)).Append(" || exit 1\n");
            script.Append(QuoteIfNeeded(claudePath)).Append(' ').Append(claudeArgs).Append('\n');
            script.Append("echo $? > ").Append(Shell.Quote(exitFile)).Append('\n');
            return script.ToString();
        }

        static string QuoteIfNeeded(string path) => path.IndexOfAny(new[] { ' ', '\t' }) >= 0 ? Shell.Quote(path) : path;
    }

    /// <summary>Watches for closed Claude sessions even when the Task Board window is not open.</summary>
    [InitializeOnLoad]
    static class ClaudeRunnerPoller {
        static ClaudeRunnerPoller() {
            EditorApplication.update += Tick;
        }

        static void Tick() {
            TaskBoardState state = TaskBoardState.instance;
            if (EditorApplication.timeSinceStartup < state.nextPollTime) return;
            state.nextPollTime = EditorApplication.timeSinceStartup + 2.0;
            if (!Directory.Exists(TaskPaths.TasksDir)) return;
            try {
                if (ClaudeRunner.PollFinishedRuns(new TaskRepository(TaskPaths.TasksDir))) state.NotifyChanged();
            } catch (IOException exception) {
                Debug.LogWarning("Task Board: " + exception.Message);
            }
        }
    }
}
