using System.Text;

namespace DevTools.TaskBoard {
    /// <summary>What a Claude session is being asked to do.</summary>
    public enum ClaudeMode {
        Mockup,
        Implement,
        Feedback
    }

    /// <summary>The workflow rules: which actions are available in which status.</summary>
    public static class TaskWorkflow {
        public static bool CanRequestMockups(TaskStatus status) =>
            status is TaskStatus.Backlog or TaskStatus.MockupReview;

        public static bool CanAssignToClaude(TaskStatus status) =>
            status is TaskStatus.Backlog or TaskStatus.MockupReview;

        public static bool CanSendBack(TaskStatus status) =>
            status is TaskStatus.Testing or TaskStatus.MockupReview;

        public static bool CanApprove(TaskStatus status) => status == TaskStatus.Testing;

        /// <summary>Whether Claude works on this task in its own worktree: the task's own choice, else the project default.</summary>
        public static bool UsesWorktree(TaskFile task, TaskBoardConfig config) {
            string choice = (task.Worktree ?? "").Trim().ToLowerInvariant();
            if (choice is "yes" or "true") return true;
            if (choice is "no" or "false") return false;
            // Tasks started before the per-task choice existed already have a branch: keep them in their worktree.
            if (!string.IsNullOrEmpty(task.Branch)) return true;
            return config.useWorktrees;
        }

        /// <summary>Status the task moves to when a session starts.</summary>
        public static TaskStatus StatusWhileRunning(ClaudeMode mode, TaskStatus current) => mode switch {
            ClaudeMode.Mockup => TaskStatus.Mockup,
            ClaudeMode.Feedback when current == TaskStatus.MockupReview => TaskStatus.Mockup,
            _ => TaskStatus.InProgress
        };

        /// <summary>Status Claude should set when it has finished a session of this kind.</summary>
        public static TaskStatus StatusWhenClaudeFinishes(ClaudeMode mode, TaskStatus current) => mode switch {
            ClaudeMode.Mockup => TaskStatus.MockupReview,
            ClaudeMode.Feedback when current == TaskStatus.Mockup => TaskStatus.MockupReview,
            _ => TaskStatus.Testing
        };
    }

    /// <summary>Everything the brief needs to know about where Claude is working.</summary>
    public sealed class BriefContext {
        public string TaskFilePath;
        public string WorkingDirectory;
        public string Branch;
        public string ProjectRoot;
        public string MediaDirectory;
        public string ExtraPrompt;
        public FeedbackEntry LatestFeedback;
    }

    /// <summary>Builds the task brief Claude reads at the start of an interactive session.</summary>
    public static partial class PromptBuilder {
        public static string InitialMessage(string taskId, string briefPath) =>
            $"Work on task {taskId}. Read and follow the brief at {briefPath.Replace('\\', '/')}";

        public static string Build(TaskFile task, ClaudeMode mode, TaskStatus statusWhenFinished, BriefContext context) {
            string Fwd(string path) => (path ?? "").Replace('\\', '/');
            string finishedKey = TaskStatusKeys.ToKey(statusWhenFinished);
            var brief = new StringBuilder();

            brief.Append("# Task brief: ").Append(task.Id).Append(" — ").Append(task.Title).Append("\n\n");
            brief.Append("This is an interactive session with the user. Ask questions whenever the goal, scope or ")
                 .Append("look is unclear, show your thinking, and iterate with them before and during the work.\n\n");

            brief.Append("## Where things are\n");
            brief.Append("- Task file (source of truth): `").Append(Fwd(context.TaskFilePath)).Append("`. ")
                 .Append("Always edit the task at this absolute path, never a copy of the Tasks folder in your working directory.\n");
            brief.Append("- Working directory: `").Append(Fwd(context.WorkingDirectory)).Append("`");
            if (!string.IsNullOrEmpty(context.Branch)) {
                brief.Append(" — a git worktree on branch `").Append(context.Branch).Append("`. ")
                     .Append("Commit your changes to this branch with clear messages. Do not merge, push or switch branches; ")
                     .Append("do not commit changes under `Tasks/`. The user merges after testing.");
            } else {
                brief.Append(" — the user's main checkout, on their current branch. They may have other uncommitted work here: ")
                     .Append("only touch what the task needs, don't switch branches, and only commit if the user asks.");
            }
            brief.Append('\n');
            brief.Append("- Attachments in the Feedback section are relative to `").Append(Fwd(context.ProjectRoot)).Append("`. ")
                 .Append("Look at screenshots directly. For videos you cannot watch, ask the user what to look for.\n");
            brief.Append("- Task media folder: `").Append(Fwd(context.MediaDirectory)).Append("`\n\n");

            brief.Append("## What to do\n");
            switch (mode) {
                case ClaudeMode.Mockup:
                    brief.Append("Produce **mockups only** — no feature code. Discuss options with the user, then save ")
                         .Append("images, HTML or other previews into `").Append(Fwd(context.MediaDirectory)).Append("/mockups/`. ")
                         .Append("If a mockup needs a scene or asset, keep it clearly separate from shipping code.\n");
                    break;
                case ClaudeMode.Implement:
                    brief.Append("Implement the task so it meets the Acceptance section. If mockups exist in the media ")
                         .Append("folder, follow the approved one. Verify your work (build, compile, tests) as the project's ")
                         .Append("own instructions require.\n");
                    break;
                case ClaudeMode.Feedback:
                    brief.Append("The user reviewed your work and sent it back. Address their latest feedback, then verify again.\n");
                    if (context.LatestFeedback != null) {
                        brief.Append("\n### Latest feedback (").Append(context.LatestFeedback.Header).Append(")\n");
                        if (context.LatestFeedback.Note.Length > 0) brief.Append(context.LatestFeedback.Note).Append('\n');
                        foreach (string attachment in context.LatestFeedback.Attachments) {
                            brief.Append("- attachment: `").Append(Fwd(attachment)).Append("`\n");
                        }
                    }
                    break;
            }

            brief.Append("\n## When you finish\n");
            brief.Append("1. Append a short entry under `## Claude log` in the task file: what you did, what to test, open questions.\n");
            brief.Append("2. Set `status: ").Append(finishedKey).Append("` in the task file's front-matter and update `updated:`.\n");
            brief.Append("3. Never set `status: done` — only the user does that.\n");
            brief.Append("4. Tell the user it is ready for review; they may keep iterating with you in this session.\n");

            if (!string.IsNullOrWhiteSpace(context.ExtraPrompt)) {
                brief.Append("\n## Project notes\n").Append(context.ExtraPrompt.Trim()).Append('\n');
            }
            return brief.ToString();
        }
    }
}
