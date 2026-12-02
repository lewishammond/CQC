using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace DevTools.TaskBoard {
    public enum PlayerFeedbackState {
        New,
        Triaged,
        Dismissed
    }

    /// <summary>
    /// One piece of feedback from players (a Discord message, Steam review, playtest note…), stored as
    /// <c>Tasks/Feedback/F-0001-slug.md</c>. Claude triages new items into tasks.
    /// </summary>
    public sealed class PlayerFeedbackItem {
        public const string MessageSection = "Message";
        public const string AttachmentsSection = "Attachments";
        public const string TriageSection = "Triage";

        public TaskFile Document { get; }

        public PlayerFeedbackItem(TaskFile document) {
            Document = document;
        }

        public string Id => Document.Id;
        public string Source { get => Document.Get("source"); set => Document.Set("source", value); }
        public string Player { get => Document.Get("player"); set => Document.Set("player", value); }
        public string Received { get => Document.Get("received"); set => Document.Set("received", value); }
        public string Message { get => Document.GetSection(MessageSection); set => Document.SetSection(MessageSection, value); }
        public string TriageNotes => Document.GetSection(TriageSection);

        public PlayerFeedbackState State {
            get => ParseState(Document.Get("status"));
            set => Document.Set("status", value.ToString().ToLowerInvariant());
        }

        /// <summary>Task ids created from (or linked to) this feedback.</summary>
        public List<string> LinkedTasks => SplitIds(Document.Get("tasks"));

        public List<string> Attachments {
            get {
                var paths = new List<string>();
                foreach (string line in Document.GetSection(AttachmentsSection).Split('\n')) {
                    if (line.StartsWith(TaskFile.AttachmentPrefix, StringComparison.Ordinal)) {
                        paths.Add(line.Substring(TaskFile.AttachmentPrefix.Length).Trim());
                    }
                }
                return paths;
            }
        }

        /// <summary>One-line summary for cards.</summary>
        public string Summary {
            get {
                string first = Message.Split('\n').FirstOrDefault(line => line.Trim().Length > 0) ?? "";
                return first.Length > 90 ? first.Substring(0, 87) + "…" : first;
            }
        }

        public static PlayerFeedbackState ParseState(string value) {
            switch ((value ?? "").Trim().ToLowerInvariant()) {
                case "triaged": return PlayerFeedbackState.Triaged;
                case "dismissed": return PlayerFeedbackState.Dismissed;
                default: return PlayerFeedbackState.New;
            }
        }

        public static List<string> SplitIds(string value) =>
            (value ?? "").Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(id => id.Trim()).ToList();
    }

    /// <summary>Reads and writes player feedback files in <c>Tasks/Feedback/</c>.</summary>
    public sealed class PlayerFeedbackRepository {
        public const string FolderName = "Feedback";
        public const string IdPrefix = "F";

        public string Directory { get; }

        public PlayerFeedbackRepository(string tasksDirectory) {
            Directory = Path.Combine(tasksDirectory, FolderName);
        }

        public List<PlayerFeedbackItem> LoadAll() {
            var items = new List<PlayerFeedbackItem>();
            if (!System.IO.Directory.Exists(Directory)) return items;
            foreach (string path in System.IO.Directory.GetFiles(Directory, IdPrefix + "-*.md")) {
                try {
                    TaskFile document = TaskFile.Parse(File.ReadAllText(path), path);
                    if (document.Id.Length > 0) items.Add(new PlayerFeedbackItem(document));
                } catch (IOException) {
                    // Mid-write; the watcher will fire again.
                }
            }
            return items.OrderByDescending(item => item.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public PlayerFeedbackItem Find(string id) => LoadAll().FirstOrDefault(item => item.Id == id);

        /// <param name="attachments">Absolute paths; files are copied into the item's media folder.</param>
        public PlayerFeedbackItem Create(string source, string player, string received, string message, IEnumerable<string> attachments) {
            System.IO.Directory.CreateDirectory(Directory);
            string id = TaskRepository.NextId(IdPrefix, System.IO.Directory.GetFiles(Directory, "*.md").Select(Path.GetFileName));
            string firstLine = (message ?? "").Split('\n').FirstOrDefault(line => line.Trim().Length > 0) ?? "feedback";

            var document = new TaskFile { Path = Path.Combine(Directory, $"{id}-{TaskRepository.Slug(firstLine)}.md") };
            document.Id = id;
            var item = new PlayerFeedbackItem(document) {
                Source = source?.Trim() ?? "",
                Player = player?.Trim() ?? "",
                Received = string.IsNullOrWhiteSpace(received)
                    ? DateTime.Now.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                    : received.Trim(),
                State = PlayerFeedbackState.New
            };
            document.Set("tasks", "");
            document.Created = DateTime.Now.ToString(TaskFile.TimestampFormat, CultureInfo.InvariantCulture);
            item.Message = message ?? "";

            var lines = new StringBuilder();
            foreach (string path in attachments ?? Enumerable.Empty<string>()) {
                string stored = FeedbackCapture.ImportFile(id, path);
                lines.Append(TaskFile.AttachmentPrefix).Append(TaskPaths.ToProjectRelative(stored)).Append('\n');
            }
            document.SetSection(PlayerFeedbackItem.AttachmentsSection, lines.ToString());
            document.SetSection(PlayerFeedbackItem.TriageSection, "");
            Save(item);
            return item;
        }

        public void Modify(string id, Action<PlayerFeedbackItem> change) {
            PlayerFeedbackItem item = Find(id);
            if (item == null) return;
            change(item);
            Save(item);
        }

        static void Save(PlayerFeedbackItem item) {
            File.WriteAllText(item.Document.Path, item.Document.Serialize(), new UTF8Encoding(false));
        }
    }

    public static partial class PromptBuilder {
        /// <summary>Brief for an interactive session that turns new player feedback into tasks.</summary>
        public static string BuildTriage(IList<string> newFeedbackPaths, string tasksDirectory, string feedbackDirectory,
                                         string taskIdPrefix, string projectRoot, string extraPrompt) {
            string Fwd(string path) => (path ?? "").Replace('\\', '/');
            var brief = new StringBuilder();
            brief.Append("# Player feedback triage\n\n");
            brief.Append("This is an interactive session with the user. Your job is to turn new player feedback into ")
                 .Append("well-scoped tasks on the Task Board, agreeing them with the user first. Don't change any game code.\n\n");

            brief.Append("## New feedback\n");
            foreach (string path in newFeedbackPaths) brief.Append("- `").Append(Fwd(path)).Append("`\n");
            brief.Append("\nAttachment paths inside these files are relative to `").Append(Fwd(projectRoot))
                 .Append("`. Look at screenshots; for videos, ask the user what happens in them.\n\n");

            brief.Append("## Steps\n");
            brief.Append("1. Read every new item, then the existing tasks in `").Append(Fwd(tasksDirectory)).Append("/*.md` ")
                 .Append("(top level only) so you don't duplicate work that is already planned or done.\n");
            brief.Append("2. Group related or duplicate points across players. Note how many players raised each one; ")
                 .Append("that is useful priority signal.\n");
            brief.Append("3. Propose to the user: the new tasks (title, a description in your own words, acceptance), which ")
                 .Append("feedback each comes from, items that belong on an existing task, and items you'd dismiss, with reasons. ")
                 .Append("Ask about anything ambiguous. **Wait for the user's go-ahead** and apply their edits.\n");
            brief.Append("4. Create the agreed tasks as the taskboard skill describes (next `").Append(taskIdPrefix)
                 .Append("-NNNN` id, `status: backlog`, `assignee: me`, `author: claude`), adding `from: F-0001, F-0003` ")
                 .Append("to the front-matter and a short quote of the player feedback in the Description. For points that ")
                 .Append("belong on an existing task, add them to that task's Description and its `from:` list.\n");
            brief.Append("5. Update each feedback file in `").Append(Fwd(feedbackDirectory)).Append("`: set `status: triaged` with ")
                 .Append("`tasks: T-0005, T-0006`, or `status: dismissed`, and write a line under `## Triage` explaining what ")
                 .Append("happened. Leave `## Message` untouched.\n");
            brief.Append("6. Summarise what you created for the user. Don't start work on the tasks; the user assigns them from the board.\n");

            if (!string.IsNullOrWhiteSpace(extraPrompt)) {
                brief.Append("\n## Project notes\n").Append(extraPrompt.Trim()).Append('\n');
            }
            return brief.ToString();
        }
    }
}
