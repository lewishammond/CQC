using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DevTools.TaskBoard {
    /// <summary>Kanban board for the Markdown tasks in <c>Tasks/</c>, with Claude sessions and feedback capture.</summary>
    public sealed partial class TaskBoardWindow : EditorWindow {
        const string StyleSheetPath = "Packages/com.devtools.taskboard/Editor/UI/TaskBoard.uss";

        [SerializeField] string selectedId = "";
        [SerializeField] string filter = "";
        [SerializeField] bool showDone = true;
        [SerializeField] string draftNote = "";
        [SerializeField] string newTaskTitle = "";
        [SerializeField] List<string> pendingAttachments = new();
        [SerializeField] bool feedbackMode;

        TaskRepository repository;
        List<TaskFile> tasks = new();
        FileSystemWatcher watcher;
        volatile bool filesChanged;
        bool detailDirty;
        double nextReloadTime;
        int seenStateVersion = -1;
        readonly Dictionary<string, Texture2D> thumbnails = new();

        VisualElement boardRoot;
        ScrollView detailRoot;
        Toolbar toolbar;

        [MenuItem("Window/Task Board", priority = 2000)]
        public static void Open() {
            var window = GetWindow<TaskBoardWindow>();
            window.titleContent = new GUIContent("Task Board", EditorGUIUtility.IconContent("d_UnityEditor.ConsoleWindow").image);
            window.minSize = new Vector2(700, 400);
        }

        void OnEnable() {
            repository = new TaskRepository(TaskPaths.TasksDir);
            feedbackRepository = new PlayerFeedbackRepository(TaskPaths.TasksDir);
            StartWatcher();
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
        }

        void OnDisable() {
            EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            watcher?.Dispose();
            watcher = null;
            foreach (Texture2D texture in thumbnails.Values) DestroyImmediate(texture);
            thumbnails.Clear();
        }

        void StartWatcher() {
            watcher?.Dispose();
            watcher = null;
            if (!Directory.Exists(TaskPaths.TasksDir)) return;
            watcher = new FileSystemWatcher(TaskPaths.TasksDir) {
                IncludeSubdirectories = true,
                NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite | NotifyFilters.Size | NotifyFilters.DirectoryName
            };
            FileSystemEventHandler onChange = (_, _) => filesChanged = true;
            watcher.Changed += onChange;
            watcher.Created += onChange;
            watcher.Deleted += onChange;
            watcher.Renamed += (_, _) => filesChanged = true;
            watcher.EnableRaisingEvents = true;
        }

        void Update() {
            int version = TaskBoardState.instance.changeVersion;
            bool stateChanged = version != seenStateVersion;
            if ((!filesChanged && !stateChanged && !detailDirty) || EditorApplication.timeSinceStartup < nextReloadTime) return;
            nextReloadTime = EditorApplication.timeSinceStartup + 0.5;
            filesChanged = false;
            seenStateVersion = version;
            Reload();
        }

        void OnPlayModeChanged(PlayModeStateChange change) {
            if (change != PlayModeStateChange.ExitingPlayMode || !FeedbackCapture.IsRecording) return;
            string taskId = TaskBoardState.instance.recordingTaskId;
            string video = FeedbackCapture.StopRecording();
            if (video != null && taskId == selectedId) pendingAttachments.Add(video);
            detailDirty = true;
        }

        // ---------------------------------------------------------------- layout

        public void CreateGUI() {
            var styleSheet = AssetDatabase.LoadAssetAtPath<StyleSheet>(StyleSheetPath);
            if (styleSheet != null) rootVisualElement.styleSheets.Add(styleSheet);
            rootVisualElement.AddToClassList("tb-root");

            toolbar = new Toolbar();
            rootVisualElement.Add(toolbar);
            RebuildToolbar();

            var split = new TwoPaneSplitView(1, 380, TwoPaneSplitViewOrientation.Horizontal);
            split.style.flexGrow = 1;
            boardRoot = new VisualElement();
            boardRoot.AddToClassList("tb-board");
            detailRoot = new ScrollView(ScrollViewMode.Vertical);
            detailRoot.AddToClassList("tb-detail");
            split.Add(boardRoot);
            split.Add(detailRoot);
            rootVisualElement.Add(split);

            Reload();
        }

        void RebuildToolbar() {
            toolbar.Clear();

            var tasksTab = new ToolbarToggle { text = "Tasks", value = !feedbackMode };
            tasksTab.RegisterValueChangedCallback(_ => SetFeedbackMode(false));
            toolbar.Add(tasksTab);
            int newFeedback = feedbackItems.Count(item => item.State == PlayerFeedbackState.New);
            var feedbackTab = new ToolbarToggle {
                text = newFeedback > 0 ? $"Player feedback ({newFeedback} new)" : "Player feedback",
                value = feedbackMode
            };
            feedbackTab.RegisterValueChangedCallback(_ => SetFeedbackMode(true));
            toolbar.Add(feedbackTab);
            var gap = new ToolbarSpacer();
            gap.style.width = 12;
            toolbar.Add(gap);

            if (feedbackMode) {
                BuildFeedbackToolbar(toolbar);
                return;
            }

            var titleField = new TextField { value = newTaskTitle };
            titleField.AddToClassList("tb-new-title");
            titleField.textEdition.placeholder = "New task title…";
            titleField.RegisterValueChangedCallback(evt => newTaskTitle = evt.newValue);
            titleField.RegisterCallback<KeyDownEvent>(evt => {
                if (evt.keyCode is KeyCode.Return or KeyCode.KeypadEnter) CreateTask(titleField);
            }, TrickleDown.TrickleDown);
            toolbar.Add(titleField);
            toolbar.Add(new ToolbarButton(() => CreateTask(titleField)) { text = "Add task" });

            toolbar.Add(new ToolbarSpacer { flex = true });

            var search = new ToolbarSearchField { value = filter };
            search.RegisterValueChangedCallback(evt => {
                filter = evt.newValue;
                RebuildBoard();
            });
            toolbar.Add(search);

            var doneToggle = new ToolbarToggle { text = "Show done", value = showDone };
            doneToggle.RegisterValueChangedCallback(evt => {
                showDone = evt.newValue;
                RebuildBoard();
            });
            toolbar.Add(doneToggle);

            toolbar.Add(new ToolbarButton(Reload) { text = "Refresh" });

            var menu = new ToolbarMenu { text = "More" };
            menu.menu.AppendAction("Install Claude skill into this project", _ => InstallClaudeSkill());
            menu.menu.AppendAction("Open Tasks folder", _ => {
                EnsureTasksFolder();
                EditorUtility.RevealInFinder(TaskPaths.TasksDir + Path.DirectorySeparatorChar);
            });
            menu.menu.AppendAction("Edit project config (taskboard.json)", _ => {
                EnsureTasksFolder();
                string path = Path.Combine(TaskPaths.TasksDir, TaskBoardConfig.FileName);
                if (!File.Exists(path)) repository.Config.Save(TaskPaths.TasksDir);
                EditorUtility.OpenWithDefaultApp(path);
            });
            menu.menu.AppendAction("Edit my settings (UserSettings/TaskBoard.json)", _ => {
                TaskBoardUserSettings settings = TaskBoardUserSettings.Load();
                settings.Save();
                EditorUtility.OpenWithDefaultApp(Path.Combine(TaskPaths.ProjectRoot, "UserSettings", "TaskBoard.json"));
            });
            toolbar.Add(menu);
        }

        void SetFeedbackMode(bool enabled) {
            feedbackMode = enabled;
            RebuildToolbar();
            RebuildBoard();
            RebuildDetail();
        }

        void CreateTask(TextField titleField) {
            string title = newTaskTitle.Trim();
            if (title.Length == 0) return;
            EnsureTasksFolder();
            TaskFile task = repository.Create(title, TaskBoardUserSettings.Load().displayName);
            newTaskTitle = "";
            titleField.SetValueWithoutNotify("");
            selectedId = task.Id;
            Reload();
        }

        void EnsureTasksFolder() {
            bool existed = Directory.Exists(TaskPaths.TasksDir);
            Directory.CreateDirectory(TaskPaths.TasksDir);
            string ignore = Path.Combine(TaskPaths.TasksDir, ".gitignore");
            if (!File.Exists(ignore)) {
                File.WriteAllText(ignore, "# Task Board: screenshots, recordings, mockups and session files stay local\n.media/\n");
            }
            if (!existed) StartWatcher();
        }

        void InstallClaudeSkill() {
            var package = UnityEditor.PackageManager.PackageInfo.FindForAssembly(typeof(TaskBoardWindow).Assembly);
            string source = package == null ? null : Path.Combine(package.resolvedPath, "Claude~", "skills", "taskboard", "SKILL.md");
            if (source == null || !File.Exists(source)) {
                EditorUtility.DisplayDialog("Task Board", "Could not find the skill file inside the package.", "OK");
                return;
            }
            string target = Path.Combine(TaskPaths.ProjectRoot, ".claude", "skills", "taskboard", "SKILL.md");
            if (File.Exists(target) && !EditorUtility.DisplayDialog("Task Board", "Overwrite the existing taskboard skill?", "Overwrite", "Cancel")) return;
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.Copy(source, target, true);
            EditorUtility.DisplayDialog("Task Board", $"Installed the Claude skill to\n{target}", "OK");
        }

        // ---------------------------------------------------------------- data

        void Reload() {
            if (boardRoot == null) return;
            repository.ReloadConfig();
            tasks = repository.LoadAll();
            feedbackItems = feedbackRepository.LoadAll();
            RebuildToolbarLabelsIfNeeded();
            RebuildBoard();

            // Don't rebuild the detail pane under the user's cursor while they are typing.
            if (rootVisualElement.focusController?.focusedElement is VisualElement focused && detailRoot.Contains(focused) &&
                focused is TextField or TextElement) {
                detailDirty = true;
                return;
            }
            detailDirty = false;
            RebuildDetail();
        }

        TaskFile Selected => tasks.FirstOrDefault(task => task.Id == selectedId);

        void Select(string id) {
            if (selectedId != id) {
                pendingAttachments.Clear();
                draftNote = "";
            }
            selectedId = id;
            RebuildBoard();
            RebuildDetail();
        }

        void Modify(string id, Action<TaskFile> change) {
            repository.Modify(id, change);
            Reload();
        }

        // ---------------------------------------------------------------- board

        void RebuildBoard() {
            if (boardRoot == null) return;
            boardRoot.Clear();
            if (feedbackMode) {
                RebuildFeedbackBoard();
                return;
            }
            foreach (TaskStatus status in Enum.GetValues(typeof(TaskStatus))) {
                if (status == TaskStatus.Done && !showDone) continue;
                List<TaskFile> inColumn = tasks.Where(task => task.Status == status && Matches(task)).ToList();

                var column = new VisualElement();
                column.AddToClassList("tb-column");
                var header = new Label($"{TaskStatusKeys.ToLabel(status)}  {inColumn.Count}");
                header.AddToClassList("tb-column-header");
                column.Add(header);

                var cards = new ScrollView(ScrollViewMode.Vertical);
                cards.AddToClassList("tb-cards");
                foreach (TaskFile task in inColumn) cards.Add(BuildCard(task));
                column.Add(cards);
                boardRoot.Add(column);
            }
        }

        bool Matches(TaskFile task) {
            if (string.IsNullOrWhiteSpace(filter)) return true;
            return task.Title.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   task.Id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        VisualElement BuildCard(TaskFile task) {
            var card = new VisualElement();
            card.AddToClassList("tb-card");
            if (task.Id == selectedId) card.AddToClassList("tb-card--selected");

            var title = new Label(task.Title);
            title.AddToClassList("tb-card-title");
            card.Add(title);

            var meta = new VisualElement();
            meta.AddToClassList("tb-card-meta");
            meta.Add(new Label(task.Id) { name = "id" });
            var assignee = new Label(task.IsAssignedToClaude ? "Claude" : task.Assignee);
            assignee.AddToClassList(task.IsAssignedToClaude ? "tb-chip--claude" : "tb-chip");
            assignee.AddToClassList("tb-chip");
            meta.Add(assignee);
            RunRecord run = RunRecord.Load(task.Id);
            if (run != null && run.IsActive) {
                var live = new Label("● session open");
                live.AddToClassList("tb-live");
                meta.Add(live);
            }
            int feedbackCount = task.GetFeedback().Count;
            if (feedbackCount > 0) meta.Add(new Label($"✎ {feedbackCount}"));
            card.Add(meta);

            string id = task.Id;
            card.RegisterCallback<ClickEvent>(_ => Select(id));
            card.AddManipulator(new ContextualMenuManipulator(evt => {
                foreach (TaskStatus status in Enum.GetValues(typeof(TaskStatus))) {
                    TaskStatus target = status;
                    evt.menu.AppendAction($"Move to/{TaskStatusKeys.ToLabel(status)}", _ => Modify(id, file => file.Status = target),
                        task.Status == status ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
                }
                evt.menu.AppendAction("Open task file", _ => EditorUtility.OpenWithDefaultApp(task.Path));
            }));
            return card;
        }

        // ---------------------------------------------------------------- detail

        void RebuildDetail() {
            if (detailRoot == null) return;
            detailRoot.Clear();
            if (feedbackMode) {
                RebuildFeedbackDetail();
                return;
            }
            TaskFile task = Selected;
            if (task == null) {
                var hint = new Label(tasks.Count == 0
                    ? "No tasks yet. Type a title in the toolbar and press Add task.\nClaude can add tasks too (install the skill from More)."
                    : "Select a task.");
                hint.AddToClassList("tb-hint");
                detailRoot.Add(hint);
                return;
            }
            string id = task.Id;
            RunRecord run = RunRecord.Load(id);
            bool running = run != null && run.IsActive;

            var idLabel = new Label($"{id}  ·  created {task.Created} by {task.Author}  ·  updated {task.Updated}");
            idLabel.AddToClassList("tb-subtle");
            detailRoot.Add(idLabel);

            var title = new TextField { value = task.Title, isDelayed = true };
            title.AddToClassList("tb-title");
            title.RegisterValueChangedCallback(evt => Modify(id, file => file.Title = evt.newValue));
            detailRoot.Add(title);

            var row = new VisualElement();
            row.AddToClassList("tb-row");
            var statusField = new EnumField("Status", task.Status);
            statusField.RegisterValueChangedCallback(evt => Modify(id, file => file.Status = (TaskStatus)evt.newValue));
            row.Add(statusField);
            var choices = new List<string> { "me", "claude" };
            if (!choices.Contains(task.Assignee) && task.Assignee.Length > 0) choices.Add(task.Assignee);
            var assigneeField = new DropdownField("Assignee", choices, Math.Max(0, choices.IndexOf(task.Assignee)));
            assigneeField.RegisterValueChangedCallback(evt => Modify(id, file => file.Assignee = evt.newValue));
            row.Add(assigneeField);
            row.Add(BuildWorktreeChoice(task));
            detailRoot.Add(row);

            List<string> sources = PlayerFeedbackItem.SplitIds(task.From);
            if (sources.Count > 0) {
                var fromRow = new VisualElement();
                fromRow.AddToClassList("tb-row");
                fromRow.Add(new Label("From player feedback:"));
                foreach (string source in sources) {
                    string feedbackId = source;
                    fromRow.Add(new Button(() => SelectFeedback(feedbackId)) { text = feedbackId });
                }
                detailRoot.Add(fromRow);
            }

            detailRoot.Add(BuildActions(task, run, running));

            detailRoot.Add(SectionHeader("Description"));
            detailRoot.Add(SectionEditor(id, task, TaskFile.DescriptionSection));
            detailRoot.Add(SectionHeader("Acceptance"));
            detailRoot.Add(SectionEditor(id, task, TaskFile.AcceptanceSection));

            string mockupsDir = Path.Combine(TaskPaths.MediaDir(id), "mockups");
            if (Directory.Exists(mockupsDir)) {
                string[] mockups = Directory.GetFiles(mockupsDir);
                if (mockups.Length > 0) {
                    detailRoot.Add(SectionHeader("Mockups"));
                    var gallery = new VisualElement();
                    gallery.AddToClassList("tb-gallery");
                    foreach (string file in mockups) gallery.Add(BuildAttachment(file));
                    detailRoot.Add(gallery);
                }
            }

            string log = task.GetSection(TaskFile.ClaudeLogSection);
            if (log.Length > 0) {
                detailRoot.Add(SectionHeader("Claude log"));
                var logField = new TextField { value = log, multiline = true, isReadOnly = true };
                logField.AddToClassList("tb-log");
                detailRoot.Add(logField);
            }

            detailRoot.Add(SectionHeader("Feedback"));
            foreach (FeedbackEntry entry in task.GetFeedback()) detailRoot.Add(BuildFeedbackEntry(entry));
            detailRoot.Add(BuildComposer(task, running));

            var footer = new VisualElement();
            footer.AddToClassList("tb-row");
            footer.Add(new Button(() => EditorUtility.OpenWithDefaultApp(task.Path)) { text = "Open task file" });
            footer.Add(new Button(() => {
                Directory.CreateDirectory(TaskPaths.MediaDir(id));
                EditorUtility.RevealInFinder(TaskPaths.MediaDir(id) + Path.DirectorySeparatorChar);
            }) { text = "Show media folder" });
            detailRoot.Add(footer);
        }

        VisualElement BuildActions(TaskFile task, RunRecord run, bool running) {
            string id = task.Id;
            var actions = new VisualElement();
            actions.AddToClassList("tb-actions");

            if (running) {
                var live = new Label("● Claude session open in a terminal window");
                live.AddToClassList("tb-live");
                actions.Add(live);
                actions.Add(new Button(() => {
                    if (!EditorUtility.DisplayDialog("Task Board", $"Close the Claude session for {id}?", "Close session", "Cancel")) return;
                    ClaudeRunner.Stop(id);
                    Reload();
                }) { text = "Stop session" });
            } else {
                if (TaskWorkflow.CanRequestMockups(task.Status)) {
                    actions.Add(new Button(() => StartClaude(id, ClaudeMode.Mockup)) { text = "Ask Claude for mockups" });
                }
                if (TaskWorkflow.CanAssignToClaude(task.Status)) {
                    string label = task.Status == TaskStatus.MockupReview ? "Approve mockups & build" : "Assign to Claude";
                    actions.Add(Primary(new Button(() => StartClaude(id, ClaudeMode.Implement)) { text = label }));
                }
                if (!string.IsNullOrEmpty(task.Session)) {
                    actions.Add(new Button(() => StartClaude(id, null)) { text = "Re-open Claude session" });
                }
                if (TaskWorkflow.CanApprove(task.Status)) {
                    string label = string.IsNullOrEmpty(task.Branch) ? "Approve (done)" : $"Approve & merge {task.Branch}";
                    actions.Add(Primary(new Button(() => Approve(id)) { text = label }));
                }
            }
            if (run != null && !string.IsNullOrEmpty(run.briefFile) && File.Exists(run.briefFile)) {
                actions.Add(new Button(() => EditorUtility.OpenWithDefaultApp(run.briefFile)) { text = "Show brief" });
            }
            if (run != null && !string.IsNullOrEmpty(run.worktree) && Directory.Exists(run.worktree)) {
                actions.Add(new Button(() => EditorUtility.RevealInFinder(run.worktree + Path.DirectorySeparatorChar)) { text = "Open worktree" });
            }
            return actions;
        }

        static Button Primary(Button button) {
            button.AddToClassList("tb-primary");
            return button;
        }

        void StartClaude(string id, ClaudeMode? mode) {
            if (!ClaudeRunner.Start(repository, id, mode, out string error)) {
                EditorUtility.DisplayDialog("Task Board", error, "OK");
            }
            Reload();
        }

        void Approve(string id) {
            TaskFile task = repository.Find(id);
            if (task == null) return;
            if (!string.IsNullOrEmpty(task.Branch) &&
                !EditorUtility.DisplayDialog("Task Board", $"Merge {task.Branch} into your current branch and remove its worktree?", "Merge", "Cancel")) {
                return;
            }
            bool ok = ClaudeRunner.ApproveAndMerge(repository, id, out string message);
            if (!ok) EditorUtility.DisplayDialog("Task Board", message, "OK");
            else if (!string.IsNullOrEmpty(task.Branch)) AssetDatabase.Refresh();
            Reload();
        }

        static Label SectionHeader(string text) {
            var label = new Label(text);
            label.AddToClassList("tb-section");
            return label;
        }

        VisualElement SectionEditor(string id, TaskFile task, string section) {
            var field = new TextField { value = task.GetSection(section), multiline = true, isDelayed = true };
            field.AddToClassList("tb-multiline");
            field.RegisterValueChangedCallback(evt => Modify(id, file => file.SetSection(section, evt.newValue)));
            return field;
        }

        VisualElement BuildFeedbackEntry(FeedbackEntry entry) {
            var box = new VisualElement();
            box.AddToClassList("tb-feedback");
            var header = new Label(entry.Header);
            header.AddToClassList("tb-subtle");
            box.Add(header);
            if (entry.Note.Length > 0) {
                var note = new Label(entry.Note);
                note.AddToClassList("tb-note");
                note.selection.isSelectable = true;
                box.Add(note);
            }
            if (entry.Attachments.Count > 0) {
                var gallery = new VisualElement();
                gallery.AddToClassList("tb-gallery");
                foreach (string attachment in entry.Attachments) gallery.Add(BuildAttachment(TaskPaths.ToAbsolute(attachment)));
                box.Add(gallery);
            }
            return box;
        }

        VisualElement BuildAttachment(string absolutePath, Action onRemove = null) {
            var item = new VisualElement();
            item.AddToClassList("tb-attachment");
            Texture2D thumbnail = LoadThumbnail(absolutePath);
            if (thumbnail != null) {
                var image = new Image { image = thumbnail, scaleMode = ScaleMode.ScaleToFit };
                image.AddToClassList("tb-thumb");
                item.Add(image);
            } else {
                string icon = File.Exists(absolutePath) ? (IsVideo(absolutePath) ? "▶" : "📄") : "…";
                var placeholder = new Label(icon);
                placeholder.AddToClassList("tb-thumb-placeholder");
                item.Add(placeholder);
            }
            item.Add(new Label(Path.GetFileName(absolutePath)) { tooltip = absolutePath });
            item.RegisterCallback<ClickEvent>(_ => {
                if (File.Exists(absolutePath)) EditorUtility.OpenWithDefaultApp(absolutePath);
            });
            if (onRemove != null) {
                var remove = new Button(onRemove) { text = "×", tooltip = "Remove from this note" };
                remove.AddToClassList("tb-remove");
                item.Add(remove);
            }
            return item;
        }

        static bool IsImage(string path) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".tga";
        }

        static bool IsVideo(string path) {
            string extension = Path.GetExtension(path).ToLowerInvariant();
            return extension is ".mp4" or ".mov" or ".webm" or ".avi" or ".mkv";
        }

        Texture2D LoadThumbnail(string path) {
            if (!File.Exists(path) || !IsImage(path)) return null;
            string key = path + "|" + File.GetLastWriteTimeUtc(path).Ticks;
            if (thumbnails.TryGetValue(key, out Texture2D cached) && cached != null) return cached;
            try {
                var texture = new Texture2D(2, 2) { hideFlags = HideFlags.HideAndDontSave };
                if (!texture.LoadImage(File.ReadAllBytes(path))) {
                    DestroyImmediate(texture);
                    return null;
                }
                thumbnails[key] = texture;
                return texture;
            } catch (IOException) {
                return null; // Still being written (e.g. screenshot at end of frame).
            }
        }

        // ---------------------------------------------------------------- feedback composer

        VisualElement BuildComposer(TaskFile task, bool running) {
            string id = task.Id;
            var composer = new VisualElement();
            composer.AddToClassList("tb-composer");

            var note = new TextField { value = draftNote, multiline = true };
            note.AddToClassList("tb-multiline");
            note.textEdition.placeholder = "Write a note… drop screenshots, videos or any file here.";
            note.RegisterValueChangedCallback(evt => draftNote = evt.newValue);
            composer.Add(note);

            if (pendingAttachments.Count > 0) {
                var gallery = new VisualElement();
                gallery.AddToClassList("tb-gallery");
                foreach (string attachment in pendingAttachments.ToList()) {
                    string path = attachment;
                    gallery.Add(BuildAttachment(path, () => {
                        pendingAttachments.Remove(path);
                        RebuildDetail();
                    }));
                }
                composer.Add(gallery);
            }

            var captureRow = new VisualElement();
            captureRow.AddToClassList("tb-row");
            captureRow.Add(new Button(() => {
                string path = EditorUtility.OpenFilePanel("Attach file", "", "");
                if (string.IsNullOrEmpty(path)) return;
                pendingAttachments.Add(FeedbackCapture.ImportFile(id, path));
                RebuildDetail();
            }) { text = "Attach file…" });
            captureRow.Add(new Button(() => Screenshot(id)) {
                text = "Screenshot Game view",
                tooltip = "In Play Mode this captures the final image (post-processing included)."
            });
            captureRow.Add(new Button(() => ShowWindowCaptureMenu(id)) { text = "Capture window ▾" });

            if (FeedbackCapture.RecorderAvailable) {
                bool recordingThis = FeedbackCapture.IsRecording && TaskBoardState.instance.recordingTaskId == id;
                var record = new Button(() => ToggleRecording(id)) {
                    text = recordingThis ? "■ Stop recording" : "● Record gameplay",
                    tooltip = "Records the Game view to MP4 while in Play Mode. Stops automatically when you leave Play Mode."
                };
                record.SetEnabled(recordingThis || (EditorApplication.isPlaying && !FeedbackCapture.IsRecording));
                if (recordingThis) record.AddToClassList("tb-recording");
                captureRow.Add(record);
            }
            composer.Add(captureRow);

            var postRow = new VisualElement();
            postRow.AddToClassList("tb-row");
            postRow.Add(new Button(() => PostFeedback(id, false)) { text = "Add note" });
            if (TaskWorkflow.CanSendBack(task.Status) && !running && !string.IsNullOrEmpty(task.Session)) {
                postRow.Add(Primary(new Button(() => PostFeedback(id, true)) {
                    text = "Send back to Claude",
                    tooltip = "Adds this note and re-opens Claude's session with it."
                }));
            }
            composer.Add(postRow);

            composer.RegisterCallback<DragUpdatedEvent>(_ => {
                DragAndDrop.visualMode = DragAndDrop.paths.Length > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            });
            composer.RegisterCallback<DragPerformEvent>(_ => {
                DragAndDrop.AcceptDrag();
                foreach (string path in DragAndDrop.paths) {
                    string full = Path.IsPathRooted(path) ? path : Path.Combine(TaskPaths.ProjectRoot, path);
                    if (File.Exists(full)) pendingAttachments.Add(FeedbackCapture.ImportFile(id, full));
                }
                RebuildDetail();
            });
            return composer;
        }

        void Screenshot(string id) {
            string path = FeedbackCapture.CaptureGameView(id);
            if (path == null) {
                EditorWindow gameView = Resources.FindObjectsOfTypeAll<EditorWindow>()
                    .FirstOrDefault(window => window.GetType().Name == "GameView");
                if (gameView == null) {
                    EditorUtility.DisplayDialog("Task Board", "Open the Game view (or enter Play Mode) first.", "OK");
                    return;
                }
                CaptureWindowDeferred(id, gameView);
                return;
            }
            pendingAttachments.Add(path);
            RebuildDetail();
        }

        void ShowWindowCaptureMenu(string id) {
            var menu = new GenericMenu();
            foreach (EditorWindow window in Resources.FindObjectsOfTypeAll<EditorWindow>()) {
                if (window == this) continue;
                EditorWindow target = window;
                string label = string.IsNullOrEmpty(window.titleContent.text) ? window.GetType().Name : window.titleContent.text;
                menu.AddItem(new GUIContent(label.Replace('/', '∕')), false, () => CaptureWindowDeferred(id, target));
            }
            menu.ShowAsContext();
        }

        void CaptureWindowDeferred(string id, EditorWindow window) {
            window.Focus();
            window.Repaint();
            // Wait two editor ticks so the window is drawn on top before grabbing its pixels.
            EditorApplication.delayCall += () => EditorApplication.delayCall += () => {
                string path = FeedbackCapture.CaptureWindow(id, window);
                if (path != null) pendingAttachments.Add(path);
                detailDirty = true;
                Focus();
            };
        }

        void ToggleRecording(string id) {
            if (FeedbackCapture.IsRecording) {
                string video = FeedbackCapture.StopRecording();
                if (video != null) pendingAttachments.Add(video);
            } else if (!FeedbackCapture.StartRecording(id)) {
                EditorUtility.DisplayDialog("Task Board", "Could not start recording. Enter Play Mode first.", "OK");
            }
            RebuildDetail();
        }

        void PostFeedback(string id, bool sendToClaude) {
            if (draftNote.Trim().Length == 0 && pendingAttachments.Count == 0) {
                EditorUtility.DisplayDialog("Task Board", "Write a note or attach something first.", "OK");
                return;
            }
            string author = TaskBoardUserSettings.Load().displayName;
            List<string> attachments = pendingAttachments.Select(TaskPaths.ToProjectRelative).ToList();
            repository.Modify(id, file => file.AddFeedback(author, draftNote, attachments));
            draftNote = "";
            pendingAttachments.Clear();
            if (sendToClaude) StartClaude(id, ClaudeMode.Feedback);
            else Reload();
        }
    }
}
