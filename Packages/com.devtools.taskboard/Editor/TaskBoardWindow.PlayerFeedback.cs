using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.UIElements;
using UnityEngine;
using UnityEngine.UIElements;

namespace DevTools.TaskBoard {
    /// <summary>Player feedback inbox and the per-task worktree choice.</summary>
    public sealed partial class TaskBoardWindow {
        [SerializeField] string selectedFeedbackId = "";
        [SerializeField] string draftSource = "";
        [SerializeField] string draftPlayer = "";
        [SerializeField] string draftReceived = "";
        [SerializeField] string draftMessage = "";
        [SerializeField] List<string> draftFeedbackAttachments = new();

        PlayerFeedbackRepository feedbackRepository;
        List<PlayerFeedbackItem> feedbackItems = new();
        int toolbarNewFeedbackCount = -1;

        // ---------------------------------------------------------------- worktree choice (task detail)

        VisualElement BuildWorktreeChoice(TaskFile task) {
            string projectDefault = repository.Config.useWorktrees ? "own worktree" : "main checkout";
            var choices = new List<string> { $"Default ({projectDefault})", "Main checkout", "Own worktree + branch" };
            string current = (task.Worktree ?? "").Trim().ToLowerInvariant();
            int index = current is "yes" or "true" ? 2 : current is "no" or "false" ? 1 : 0;

            var field = new DropdownField("Claude works in", choices, index) {
                tooltip = "Main checkout: Claude edits your project directly on your current branch.\n" +
                          "Own worktree: Claude gets a separate copy on branch task/<id>, merged when you approve.\n" +
                          "Fixed once Claude has started on the task."
            };
            field.SetEnabled(string.IsNullOrEmpty(task.Session));
            string id = task.Id;
            field.RegisterValueChangedCallback(evt => {
                int chosen = choices.IndexOf(evt.newValue);
                Modify(id, file => file.Worktree = chosen == 2 ? "yes" : chosen == 1 ? "no" : "");
            });
            return field;
        }

        // ---------------------------------------------------------------- navigation

        void SelectFeedback(string id) {
            selectedFeedbackId = id;
            if (!feedbackMode) {
                SetFeedbackMode(true);
                return;
            }
            RebuildBoard();
            RebuildDetail();
        }

        void SelectTask(string id) {
            if (feedbackMode) {
                feedbackMode = false;
                RebuildToolbar();
            }
            Select(id);
        }

        void RebuildToolbarLabelsIfNeeded() {
            int count = feedbackItems.Count(item => item.State == PlayerFeedbackState.New);
            if (count == toolbarNewFeedbackCount || toolbar == null) return;
            toolbarNewFeedbackCount = count;
            RebuildToolbar();
        }

        void BuildFeedbackToolbar(Toolbar bar) {
            bar.Add(new ToolbarButton(() => SelectFeedback("")) { text = "+ Add player feedback" });
            bar.Add(new ToolbarSpacer { flex = true });

            var search = new ToolbarSearchField { value = filter };
            search.RegisterValueChangedCallback(evt => {
                filter = evt.newValue;
                RebuildBoard();
            });
            bar.Add(search);
            bar.Add(new ToolbarButton(Reload) { text = "Refresh" });
            bar.Add(new ToolbarButton(() => {
                Directory.CreateDirectory(feedbackRepository.Directory);
                EditorUtility.RevealInFinder(feedbackRepository.Directory + Path.DirectorySeparatorChar);
            }) { text = "Open folder" });
        }

        // ---------------------------------------------------------------- board

        void RebuildFeedbackBoard() {
            foreach (PlayerFeedbackState state in Enum.GetValues(typeof(PlayerFeedbackState))) {
                List<PlayerFeedbackItem> inColumn = feedbackItems.Where(item => item.State == state && MatchesFeedback(item)).ToList();
                var column = new VisualElement();
                column.AddToClassList("tb-column");
                var header = new Label($"{state}  {inColumn.Count}");
                header.AddToClassList("tb-column-header");
                column.Add(header);

                var cards = new ScrollView(ScrollViewMode.Vertical);
                cards.AddToClassList("tb-cards");
                foreach (PlayerFeedbackItem item in inColumn) cards.Add(BuildFeedbackCard(item));
                column.Add(cards);
                boardRoot.Add(column);
            }
        }

        bool MatchesFeedback(PlayerFeedbackItem item) {
            if (string.IsNullOrWhiteSpace(filter)) return true;
            return item.Message.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   item.Player.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   item.Source.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0 ||
                   item.Id.IndexOf(filter, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        VisualElement BuildFeedbackCard(PlayerFeedbackItem item) {
            var card = new VisualElement();
            card.AddToClassList("tb-card");
            if (item.Id == selectedFeedbackId) card.AddToClassList("tb-card--selected");

            var summary = new Label(item.Summary.Length > 0 ? item.Summary : "(no text)");
            summary.AddToClassList("tb-card-title");
            card.Add(summary);

            var meta = new VisualElement();
            meta.AddToClassList("tb-card-meta");
            meta.Add(new Label(item.Id));
            string who = string.Join(" · ", new[] { item.Player, item.Source }.Where(part => part.Length > 0));
            if (who.Length > 0) {
                var chip = new Label(who);
                chip.AddToClassList("tb-chip");
                meta.Add(chip);
            }
            if (item.Attachments.Count > 0) meta.Add(new Label($"📎 {item.Attachments.Count}"));
            foreach (string taskId in item.LinkedTasks) {
                var link = new Label("→ " + taskId);
                link.AddToClassList("tb-chip--claude");
                link.AddToClassList("tb-chip");
                meta.Add(link);
            }
            card.Add(meta);

            string id = item.Id;
            card.RegisterCallback<ClickEvent>(_ => SelectFeedback(id));
            card.AddManipulator(new ContextualMenuManipulator(evt => {
                foreach (PlayerFeedbackState state in Enum.GetValues(typeof(PlayerFeedbackState))) {
                    PlayerFeedbackState target = state;
                    evt.menu.AppendAction($"Mark as/{state}", _ => ModifyFeedback(id, changed => changed.State = target),
                        item.State == state ? DropdownMenuAction.Status.Checked : DropdownMenuAction.Status.Normal);
                }
                evt.menu.AppendAction("Open file", _ => EditorUtility.OpenWithDefaultApp(item.Document.Path));
            }));
            return card;
        }

        void ModifyFeedback(string id, Action<PlayerFeedbackItem> change) {
            feedbackRepository.Modify(id, change);
            Reload();
        }

        // ---------------------------------------------------------------- detail

        void RebuildFeedbackDetail() {
            detailRoot.Add(BuildTriageBar());

            PlayerFeedbackItem item = feedbackItems.FirstOrDefault(candidate => candidate.Id == selectedFeedbackId);
            if (item == null) {
                detailRoot.Add(BuildFeedbackComposer());
                return;
            }

            string id = item.Id;
            var header = new Label($"{id}  ·  received {item.Received}");
            header.AddToClassList("tb-subtle");
            detailRoot.Add(header);

            var row = new VisualElement();
            row.AddToClassList("tb-row");
            var player = new TextField("Player") { value = item.Player, isDelayed = true };
            player.RegisterValueChangedCallback(evt => ModifyFeedback(id, changed => changed.Player = evt.newValue));
            row.Add(player);
            var source = new TextField("Source") { value = item.Source, isDelayed = true };
            source.RegisterValueChangedCallback(evt => ModifyFeedback(id, changed => changed.Source = evt.newValue));
            row.Add(source);
            var state = new EnumField("Status", item.State);
            state.RegisterValueChangedCallback(evt => ModifyFeedback(id, changed => changed.State = (PlayerFeedbackState)evt.newValue));
            row.Add(state);
            detailRoot.Add(row);

            detailRoot.Add(SectionHeader("Message"));
            var message = new TextField { value = item.Message, multiline = true, isDelayed = true };
            message.AddToClassList("tb-multiline");
            message.RegisterValueChangedCallback(evt => ModifyFeedback(id, changed => changed.Message = evt.newValue));
            detailRoot.Add(message);

            if (item.Attachments.Count > 0) {
                var gallery = new VisualElement();
                gallery.AddToClassList("tb-gallery");
                foreach (string attachment in item.Attachments) gallery.Add(BuildAttachment(TaskPaths.ToAbsolute(attachment)));
                detailRoot.Add(gallery);
            }

            if (item.LinkedTasks.Count > 0) {
                detailRoot.Add(SectionHeader("Tasks"));
                var links = new VisualElement();
                links.AddToClassList("tb-row");
                foreach (string taskId in item.LinkedTasks) {
                    string target = taskId;
                    TaskFile task = tasks.FirstOrDefault(candidate => candidate.Id == target);
                    string label = task == null ? target : $"{target}  {task.Title}  ({TaskStatusKeys.ToLabel(task.Status)})";
                    links.Add(new Button(() => SelectTask(target)) { text = label });
                }
                detailRoot.Add(links);
            }

            if (item.TriageNotes.Length > 0) {
                detailRoot.Add(SectionHeader("Triage"));
                var notes = new Label(item.TriageNotes);
                notes.AddToClassList("tb-note");
                notes.selection.isSelectable = true;
                detailRoot.Add(notes);
            }

            var footer = new VisualElement();
            footer.AddToClassList("tb-row");
            footer.Add(new Button(() => EditorUtility.OpenWithDefaultApp(item.Document.Path)) { text = "Open file" });
            if (item.State != PlayerFeedbackState.Dismissed) {
                footer.Add(new Button(() => ModifyFeedback(id, changed => changed.State = PlayerFeedbackState.Dismissed)) { text = "Dismiss" });
            }
            detailRoot.Add(footer);
        }

        VisualElement BuildTriageBar() {
            var bar = new VisualElement();
            bar.AddToClassList("tb-actions");
            RunRecord run = RunRecord.Load(ClaudeRunner.TriageRunId);
            bool running = run != null && run.IsActive;
            int newCount = feedbackItems.Count(item => item.State == PlayerFeedbackState.New);

            if (running) {
                var live = new Label("● Claude is triaging in a terminal window");
                live.AddToClassList("tb-live");
                bar.Add(live);
                bar.Add(new Button(() => {
                    ClaudeRunner.Stop(ClaudeRunner.TriageRunId);
                    Reload();
                }) { text = "Stop session" });
                return bar;
            }

            var triage = new Button(() => StartTriage(false)) {
                text = newCount > 0 ? $"Turn {newCount} new into tasks with Claude" : "No new feedback to triage",
                tooltip = "Opens an interactive Claude session that groups the new feedback, proposes tasks, and creates them once you agree."
            };
            triage.AddToClassList("tb-primary");
            triage.SetEnabled(newCount > 0);
            bar.Add(triage);
            if (run != null && !string.IsNullOrEmpty(run.sessionId)) {
                bar.Add(new Button(() => StartTriage(true)) { text = "Re-open last triage session" });
            }
            return bar;
        }

        void StartTriage(bool resume) {
            if (!ClaudeRunner.StartTriage(repository, feedbackRepository, resume, out string error)) {
                EditorUtility.DisplayDialog("Task Board", error, "OK");
            }
            Reload();
        }

        VisualElement BuildFeedbackComposer() {
            var composer = new VisualElement();
            composer.AddToClassList("tb-composer");
            var title = new Label("Add player feedback");
            title.AddToClassList("tb-section");
            composer.Add(title);
            var hint = new Label("Paste what a player said, as close to their words as you can. " +
                                 "You can paste several players' messages at once; Claude splits them during triage.");
            hint.AddToClassList("tb-subtle");
            composer.Add(hint);

            var row = new VisualElement();
            row.AddToClassList("tb-row");
            var player = new TextField("Player") { value = draftPlayer };
            player.RegisterValueChangedCallback(evt => draftPlayer = evt.newValue);
            row.Add(player);
            var source = new TextField("Source") { value = draftSource, tooltip = "Discord, Steam review, playtest, email…" };
            source.RegisterValueChangedCallback(evt => draftSource = evt.newValue);
            row.Add(source);
            if (string.IsNullOrEmpty(draftReceived)) draftReceived = DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            var received = new TextField("Received") { value = draftReceived };
            received.RegisterValueChangedCallback(evt => draftReceived = evt.newValue);
            row.Add(received);
            composer.Add(row);

            var message = new TextField { value = draftMessage, multiline = true };
            message.AddToClassList("tb-multiline");
            message.AddToClassList("tb-message");
            message.textEdition.placeholder = "Player's feedback… drop screenshots or clips here.";
            message.RegisterValueChangedCallback(evt => draftMessage = evt.newValue);
            composer.Add(message);

            if (draftFeedbackAttachments.Count > 0) {
                var gallery = new VisualElement();
                gallery.AddToClassList("tb-gallery");
                foreach (string attachment in draftFeedbackAttachments.ToList()) {
                    string path = attachment;
                    gallery.Add(BuildAttachment(path, () => {
                        draftFeedbackAttachments.Remove(path);
                        RebuildDetail();
                    }));
                }
                composer.Add(gallery);
            }

            var buttons = new VisualElement();
            buttons.AddToClassList("tb-row");
            buttons.Add(new Button(() => {
                string path = EditorUtility.OpenFilePanel("Attach file", "", "");
                if (string.IsNullOrEmpty(path)) return;
                draftFeedbackAttachments.Add(path);
                RebuildDetail();
            }) { text = "Attach file…" });
            buttons.Add(Primary(new Button(() => SaveFeedback(false)) { text = "Save" }));
            buttons.Add(new Button(() => SaveFeedback(true)) { text = "Save & add another" });
            composer.Add(buttons);

            composer.RegisterCallback<DragUpdatedEvent>(_ => {
                DragAndDrop.visualMode = DragAndDrop.paths.Length > 0 ? DragAndDropVisualMode.Copy : DragAndDropVisualMode.Rejected;
            });
            composer.RegisterCallback<DragPerformEvent>(_ => {
                DragAndDrop.AcceptDrag();
                foreach (string path in DragAndDrop.paths) {
                    string full = Path.IsPathRooted(path) ? path : Path.Combine(TaskPaths.ProjectRoot, path);
                    if (File.Exists(full)) draftFeedbackAttachments.Add(full);
                }
                RebuildDetail();
            });
            return composer;
        }

        void SaveFeedback(bool addAnother) {
            if (draftMessage.Trim().Length == 0 && draftFeedbackAttachments.Count == 0) {
                EditorUtility.DisplayDialog("Task Board", "Paste the player's feedback first.", "OK");
                return;
            }
            EnsureTasksFolder();
            PlayerFeedbackItem item = feedbackRepository.Create(draftSource, draftPlayer, draftReceived, draftMessage, draftFeedbackAttachments);
            draftMessage = "";
            draftPlayer = "";
            draftFeedbackAttachments.Clear();
            // Keep source and date: a batch usually comes from one place on one day.
            selectedFeedbackId = addAnother ? "" : item.Id;
            Reload();
        }
    }
}
