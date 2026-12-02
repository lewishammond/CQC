using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace DevTools.TaskBoard {
    /// <summary>Where a task is in the workflow. Stored in the file as a kebab-case key.</summary>
    public enum TaskStatus {
        Backlog,
        Mockup,
        MockupReview,
        InProgress,
        Testing,
        Done
    }

    /// <summary>One feedback entry parsed from a task's Feedback section.</summary>
    public sealed class FeedbackEntry {
        public string Header;
        public string Note;
        public readonly List<string> Attachments = new();
    }

    /// <summary>
    /// A task stored as Markdown with simple YAML front-matter. Unknown keys and sections are kept, so
    /// hand edits (yours or Claude's) survive a load/save round trip.
    /// </summary>
    public sealed class TaskFile {
        public const string DescriptionSection = "Description";
        public const string AcceptanceSection = "Acceptance";
        public const string ClaudeLogSection = "Claude log";
        public const string FeedbackSection = "Feedback";
        public const string AttachmentPrefix = "- attachment: ";
        public const string TimestampFormat = "yyyy-MM-dd HH:mm";

        readonly List<KeyValuePair<string, string>> frontMatter = new();
        readonly List<Section> sections = new();
        string preamble = "";

        sealed class Section {
            public string Heading;
            public string Body;
        }

        public string Path { get; set; }

        public string Id { get => Get("id"); set => Set("id", value); }
        public string Title { get => Get("title"); set => Set("title", value); }
        public string Assignee { get => Get("assignee"); set => Set("assignee", value); }
        public string Author { get => Get("author"); set => Set("author", value); }
        public string Branch { get => Get("branch"); set => Set("branch", value); }
        public string Session { get => Get("session"); set => Set("session", value); }
        /// <summary>"yes", "no" or blank (= project default). Fixed once Claude has started on the task.</summary>
        public string Worktree { get => Get("worktree"); set => Set("worktree", value); }
        /// <summary>Comma-separated player feedback ids this task came from.</summary>
        public string From { get => Get("from"); set => Set("from", value); }
        public string Created { get => Get("created"); set => Set("created", value); }
        public string Updated { get => Get("updated"); set => Set("updated", value); }

        public TaskStatus Status {
            get => TaskStatusKeys.Parse(Get("status"));
            set => Set("status", TaskStatusKeys.ToKey(value));
        }

        public bool IsAssignedToClaude => string.Equals(Assignee, "claude", StringComparison.OrdinalIgnoreCase);

        public static TaskFile CreateNew(string id, string title, string author) {
            var task = new TaskFile();
            string now = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
            task.Id = id;
            task.Title = title;
            task.Status = TaskStatus.Backlog;
            task.Assignee = "me";
            task.Author = author;
            task.Created = now;
            task.Updated = now;
            task.SetSection(DescriptionSection, "");
            task.SetSection(AcceptanceSection, "");
            task.SetSection(ClaudeLogSection, "");
            task.SetSection(FeedbackSection, "");
            return task;
        }

        public string Get(string key) {
            foreach (var pair in frontMatter) {
                if (pair.Key == key) return pair.Value;
            }
            return "";
        }

        public void Set(string key, string value) {
            value ??= "";
            for (int i = 0; i < frontMatter.Count; i++) {
                if (frontMatter[i].Key != key) continue;
                frontMatter[i] = new KeyValuePair<string, string>(key, value);
                return;
            }
            frontMatter.Add(new KeyValuePair<string, string>(key, value));
        }

        public void Touch() {
            Updated = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
        }

        public string GetSection(string heading) {
            var section = FindSection(heading);
            return section == null ? "" : section.Body.Trim('\n', '\r');
        }

        public void SetSection(string heading, string body) {
            var section = FindSection(heading);
            if (section == null) {
                section = new Section { Heading = heading };
                sections.Add(section);
            }
            section.Body = Normalise(body).Trim('\n');
        }

        public void AppendToSection(string heading, string text) {
            string existing = GetSection(heading);
            SetSection(heading, existing.Length == 0 ? text : existing + "\n\n" + text);
        }

        /// <summary>Appends a timestamped entry to the Claude log section.</summary>
        public void AppendClaudeLog(string text) {
            string stamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
            AppendToSection(ClaudeLogSection, $"### {stamp}\n{Normalise(text).Trim()}");
        }

        /// <summary>Appends a feedback entry. Attachment paths should be relative to the project root.</summary>
        public FeedbackEntry AddFeedback(string author, string note, IEnumerable<string> attachments) {
            string stamp = DateTime.Now.ToString(TimestampFormat, CultureInfo.InvariantCulture);
            var entry = new FeedbackEntry { Header = $"{stamp} — {author}", Note = Normalise(note ?? "").Trim() };
            if (attachments != null) entry.Attachments.AddRange(attachments);

            var builder = new StringBuilder();
            builder.Append("### ").Append(entry.Header).Append('\n');
            if (entry.Note.Length > 0) builder.Append(entry.Note).Append('\n');
            foreach (string attachment in entry.Attachments) {
                builder.Append(AttachmentPrefix).Append(attachment.Replace('\\', '/')).Append('\n');
            }
            AppendToSection(FeedbackSection, builder.ToString().TrimEnd('\n'));
            return entry;
        }

        public List<FeedbackEntry> GetFeedback() {
            var entries = new List<FeedbackEntry>();
            FeedbackEntry current = null;
            var note = new StringBuilder();

            void Flush() {
                if (current == null) return;
                current.Note = note.ToString().Trim();
                entries.Add(current);
                note.Clear();
            }

            foreach (string line in GetSection(FeedbackSection).Split('\n')) {
                if (line.StartsWith("### ", StringComparison.Ordinal)) {
                    Flush();
                    current = new FeedbackEntry { Header = line.Substring(4).Trim() };
                } else if (current != null && line.StartsWith(AttachmentPrefix, StringComparison.Ordinal)) {
                    current.Attachments.Add(line.Substring(AttachmentPrefix.Length).Trim());
                } else if (current != null) {
                    note.Append(line).Append('\n');
                }
            }
            Flush();
            return entries;
        }

        public static TaskFile Parse(string text, string path = null) {
            var task = new TaskFile { Path = path };
            string[] lines = Normalise(text).Split('\n');
            int index = 0;

            if (lines.Length > 0 && lines[0].Trim() == "---") {
                index = 1;
                for (; index < lines.Length; index++) {
                    string line = lines[index];
                    if (line.Trim() == "---") {
                        index++;
                        break;
                    }
                    int colon = line.IndexOf(':');
                    if (colon <= 0) continue;
                    string key = line.Substring(0, colon).Trim();
                    task.frontMatter.Add(new KeyValuePair<string, string>(key, ParseValue(line.Substring(colon + 1))));
                }
            }

            var body = new StringBuilder();
            Section current = null;
            for (; index < lines.Length; index++) {
                string line = lines[index];
                if (line.StartsWith("## ", StringComparison.Ordinal)) {
                    Close(task, current, body);
                    current = new Section { Heading = line.Substring(3).Trim() };
                    task.sections.Add(current);
                    continue;
                }
                body.Append(line).Append('\n');
            }
            Close(task, current, body);
            return task;
        }

        static void Close(TaskFile task, Section current, StringBuilder body) {
            string text = body.ToString().Trim('\n');
            if (current == null) task.preamble = text;
            else current.Body = text;
            body.Clear();
        }

        public string Serialize() {
            var builder = new StringBuilder();
            builder.Append("---\n");
            foreach (var pair in frontMatter) {
                builder.Append(pair.Key).Append(": ").Append(FormatValue(pair.Value)).Append('\n');
            }
            builder.Append("---\n");
            if (preamble.Length > 0) builder.Append('\n').Append(preamble).Append('\n');
            foreach (var section in sections) {
                builder.Append("\n## ").Append(section.Heading).Append('\n');
                if (section.Body.Length > 0) builder.Append('\n').Append(section.Body).Append('\n');
            }
            return builder.ToString();
        }

        Section FindSection(string heading) {
            foreach (var section in sections) {
                if (string.Equals(section.Heading, heading, StringComparison.OrdinalIgnoreCase)) return section;
            }
            return null;
        }

        static string Normalise(string text) => (text ?? "").Replace("\r\n", "\n").Replace('\r', '\n');

        static string ParseValue(string raw) {
            string value = raw.Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"') {
                return value.Substring(1, value.Length - 2).Replace("\\\"", "\"").Replace("\\\\", "\\");
            }
            int comment = value.IndexOf(" #", StringComparison.Ordinal);
            return comment >= 0 ? value.Substring(0, comment).TrimEnd() : value;
        }

        static string FormatValue(string value) {
            value = (value ?? "").Replace('\n', ' ');
            bool needsQuotes = value.Length > 0 &&
                               (value.Contains(": ") || value.Contains(" #") || value[0] == '"' || value[0] == '\'' ||
                                value[0] == '#' || value != value.Trim());
            if (!needsQuotes) return value;
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }

    public static class TaskStatusKeys {
        public static string ToKey(TaskStatus status) => status switch {
            TaskStatus.Backlog => "backlog",
            TaskStatus.Mockup => "mockup",
            TaskStatus.MockupReview => "mockup-review",
            TaskStatus.InProgress => "in-progress",
            TaskStatus.Testing => "testing",
            TaskStatus.Done => "done",
            _ => "backlog"
        };

        public static string ToLabel(TaskStatus status) => status switch {
            TaskStatus.Backlog => "Backlog",
            TaskStatus.Mockup => "Mockup",
            TaskStatus.MockupReview => "Mockup Review",
            TaskStatus.InProgress => "In Progress",
            TaskStatus.Testing => "Testing",
            TaskStatus.Done => "Done",
            _ => status.ToString()
        };

        public static TaskStatus Parse(string key) {
            switch ((key ?? "").Trim().ToLowerInvariant()) {
                case "mockup": return TaskStatus.Mockup;
                case "mockup-review": return TaskStatus.MockupReview;
                case "in-progress": return TaskStatus.InProgress;
                case "testing": return TaskStatus.Testing;
                case "done": return TaskStatus.Done;
                default: return TaskStatus.Backlog;
            }
        }
    }
}
