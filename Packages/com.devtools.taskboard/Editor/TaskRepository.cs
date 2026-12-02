using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace DevTools.TaskBoard {
    /// <summary>
    /// Reads and writes task files in a folder. Every change re-reads the file first, so edits made by
    /// Claude in the meantime are not overwritten.
    /// </summary>
    public sealed class TaskRepository {
        public string Directory { get; }
        public TaskBoardConfig Config { get; private set; }

        public TaskRepository(string directory) {
            Directory = directory;
            ReloadConfig();
        }

        public void ReloadConfig() => Config = TaskBoardConfig.Load(Directory);

        public List<TaskFile> LoadAll() {
            var tasks = new List<TaskFile>();
            if (!System.IO.Directory.Exists(Directory)) return tasks;
            foreach (string path in System.IO.Directory.GetFiles(Directory, "*.md")) {
                if (Path.GetFileName(path).Equals("README.md", StringComparison.OrdinalIgnoreCase)) continue;
                TaskFile task = TryLoad(path);
                if (task != null && task.Id.Length > 0) tasks.Add(task);
            }
            return tasks.OrderBy(task => task.Id, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public TaskFile Find(string id) {
            string path = FindPath(id);
            return path == null ? null : TryLoad(path);
        }

        public string FindPath(string id) {
            if (!System.IO.Directory.Exists(Directory)) return null;
            foreach (string path in System.IO.Directory.GetFiles(Directory, id + "*.md")) {
                string name = Path.GetFileNameWithoutExtension(path);
                if (name.Equals(id, StringComparison.OrdinalIgnoreCase) ||
                    name.StartsWith(id + "-", StringComparison.OrdinalIgnoreCase)) return path;
            }
            return null;
        }

        public TaskFile Create(string title, string author) {
            System.IO.Directory.CreateDirectory(Directory);
            string id = NextId(Config.idPrefix, System.IO.Directory.GetFiles(Directory, "*.md").Select(Path.GetFileName));
            TaskFile task = TaskFile.CreateNew(id, title, author);
            task.Path = Path.Combine(Directory, $"{id}-{Slug(title)}.md");
            Save(task);
            return task;
        }

        /// <summary>Re-reads the task from disk, applies the change, stamps it and saves.</summary>
        public TaskFile Modify(string id, Action<TaskFile> change) {
            TaskFile task = Find(id);
            if (task == null) return null;
            change(task);
            task.Touch();
            Save(task);
            return task;
        }

        public void Save(TaskFile task) {
            File.WriteAllText(task.Path, task.Serialize(), new UTF8Encoding(false));
        }

        static TaskFile TryLoad(string path) {
            try {
                return TaskFile.Parse(File.ReadAllText(path), path);
            } catch (IOException) {
                return null; // Mid-write by another process; the watcher will fire again.
            }
        }

        public static string NextId(string prefix, IEnumerable<string> existingFileNames) {
            var pattern = new Regex("^" + Regex.Escape(prefix) + @"-(\d+)", RegexOptions.IgnoreCase);
            int highest = 0;
            foreach (string name in existingFileNames) {
                Match match = pattern.Match(name ?? "");
                if (match.Success) highest = Math.Max(highest, int.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
            }
            return $"{prefix}-{(highest + 1).ToString("0000", CultureInfo.InvariantCulture)}";
        }

        public static string Slug(string title) {
            string slug = Regex.Replace((title ?? "").ToLowerInvariant(), "[^a-z0-9]+", "-").Trim('-');
            if (slug.Length > 40) slug = slug.Substring(0, 40).TrimEnd('-');
            return slug.Length == 0 ? "task" : slug;
        }
    }
}
