using System.IO;
using System.Linq;
using NUnit.Framework;

namespace DevTools.TaskBoard.Tests {
    public sealed class TaskFileTests {
        const string Sample =
            "---\n" +
            "id: T-0007\n" +
            "title: \"Fix: shield bar\"\n" +
            "status: in-progress\n" +
            "assignee: claude\n" +
            "custom: kept\n" +
            "---\n" +
            "\n## Description\n\nLine one\nLine two\n" +
            "\n## Notes\n\nHand-written section\n" +
            "\n## Feedback\n\n### 2026-12-01 10:00 — me\nIt flickers\n- attachment: Tasks/.media/T-0007/a.png\n";

        [Test]
        public void ParsesFrontMatterSectionsAndQuotedValues() {
            TaskFile task = TaskFile.Parse(Sample);
            Assert.AreEqual("T-0007", task.Id);
            Assert.AreEqual("Fix: shield bar", task.Title);
            Assert.AreEqual(TaskStatus.InProgress, task.Status);
            Assert.IsTrue(task.IsAssignedToClaude);
            Assert.AreEqual("Line one\nLine two", task.GetSection(TaskFile.DescriptionSection));
        }

        [Test]
        public void RoundTripKeepsUnknownKeysAndSections() {
            TaskFile once = TaskFile.Parse(Sample);
            TaskFile twice = TaskFile.Parse(once.Serialize());
            Assert.AreEqual("kept", twice.Get("custom"));
            Assert.AreEqual("Hand-written section", twice.GetSection("Notes"));
            Assert.AreEqual("Fix: shield bar", twice.Title);
            Assert.AreEqual(once.Serialize(), twice.Serialize());
        }

        [Test]
        public void ParsesWindowsLineEndings() {
            TaskFile task = TaskFile.Parse(Sample.Replace("\n", "\r\n"));
            Assert.AreEqual("T-0007", task.Id);
            Assert.AreEqual("Line one\nLine two", task.GetSection(TaskFile.DescriptionSection));
        }

        [Test]
        public void FeedbackEntriesKeepNotesAndAttachments() {
            TaskFile task = TaskFile.Parse(Sample);
            task.AddFeedback("me", "Second pass\nstill off", new[] { "Tasks/.media/T-0007/b.mp4" });

            var entries = TaskFile.Parse(task.Serialize()).GetFeedback();
            Assert.AreEqual(2, entries.Count);
            Assert.AreEqual("It flickers", entries[0].Note);
            CollectionAssert.AreEqual(new[] { "Tasks/.media/T-0007/a.png" }, entries[0].Attachments);
            Assert.AreEqual("Second pass\nstill off", entries[1].Note);
            CollectionAssert.AreEqual(new[] { "Tasks/.media/T-0007/b.mp4" }, entries[1].Attachments);
            StringAssert.EndsWith("— me", entries[1].Header);
        }

        [Test]
        public void ClaudeLogAppendsTimestampedEntries() {
            TaskFile task = TaskFile.CreateNew("T-0001", "A", "me");
            task.AppendClaudeLog("first");
            task.AppendClaudeLog("second");
            string log = task.GetSection(TaskFile.ClaudeLogSection);
            Assert.AreEqual(2, log.Split('\n').Count(line => line.StartsWith("### ")));
            StringAssert.Contains("first", log);
            StringAssert.Contains("second", log);
        }

        [Test]
        public void NewTaskStartsInBacklogAssignedToMe() {
            TaskFile task = TaskFile.CreateNew("T-0001", "Title", "claude");
            Assert.AreEqual(TaskStatus.Backlog, task.Status);
            Assert.AreEqual("me", task.Assignee);
            Assert.AreEqual("claude", task.Author);
        }

        [TestCase(TaskStatus.Backlog)]
        [TestCase(TaskStatus.Mockup)]
        [TestCase(TaskStatus.MockupReview)]
        [TestCase(TaskStatus.InProgress)]
        [TestCase(TaskStatus.Testing)]
        [TestCase(TaskStatus.Done)]
        public void StatusKeysRoundTrip(TaskStatus status) {
            Assert.AreEqual(status, TaskStatusKeys.Parse(TaskStatusKeys.ToKey(status)));
        }
    }

    public sealed class TaskRepositoryTests {
        string directory;

        [SetUp]
        public void SetUp() {
            directory = Path.Combine(Path.GetTempPath(), "TaskBoardTests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(directory);
        }

        [TearDown]
        public void TearDown() {
            if (Directory.Exists(directory)) Directory.Delete(directory, true);
        }

        [Test]
        public void NextIdIsHighestExistingPlusOne() {
            Assert.AreEqual("T-0001", TaskRepository.NextId("T", new string[0]));
            Assert.AreEqual("T-0013", TaskRepository.NextId("T", new[] { "T-0002-a.md", "T-0012-b.md", "X-0099-c.md", "README.md" }));
        }

        [Test]
        public void SlugIsLowerCaseAndBounded() {
            Assert.AreEqual("shield-bar-flickers-on-respawn", TaskRepository.Slug("Shield bar: flickers on respawn!"));
            Assert.LessOrEqual(TaskRepository.Slug(new string('a', 100)).Length, 40);
            Assert.AreEqual("task", TaskRepository.Slug("!!!"));
        }

        [Test]
        public void CreateFindAndModifyUseFilesOnDisk() {
            var repository = new TaskRepository(directory);
            TaskFile first = repository.Create("First task", "me");
            TaskFile second = repository.Create("Second task", "claude");
            Assert.AreEqual("T-0001", first.Id);
            Assert.AreEqual("T-0002", second.Id);
            Assert.IsTrue(File.Exists(Path.Combine(directory, "T-0002-second-task.md")));

            // Simulate Claude editing the file, then the window modifying another field.
            string path = repository.FindPath("T-0001");
            File.WriteAllText(path, File.ReadAllText(path).Replace("status: backlog", "status: testing"));
            repository.Modify("T-0001", task => task.Assignee = "claude");

            TaskFile reloaded = repository.Find("T-0001");
            Assert.AreEqual(TaskStatus.Testing, reloaded.Status, "Modify must not overwrite external edits");
            Assert.AreEqual("claude", reloaded.Assignee);
            Assert.AreEqual(2, repository.LoadAll().Count);
        }

        [Test]
        public void FindDoesNotMatchLongerIds() {
            var repository = new TaskRepository(directory);
            File.WriteAllText(Path.Combine(directory, "T-00010-x.md"), "---\nid: T-00010\n---\n");
            Assert.IsNull(repository.Find("T-0001"));
        }
    }

    public sealed class TaskWorkflowTests {
        [Test]
        public void ActionsAreOfferedInTheRightStatuses() {
            Assert.IsTrue(TaskWorkflow.CanAssignToClaude(TaskStatus.Backlog));
            Assert.IsTrue(TaskWorkflow.CanAssignToClaude(TaskStatus.MockupReview));
            Assert.IsFalse(TaskWorkflow.CanAssignToClaude(TaskStatus.Testing));
            Assert.IsTrue(TaskWorkflow.CanRequestMockups(TaskStatus.Backlog));
            Assert.IsTrue(TaskWorkflow.CanSendBack(TaskStatus.Testing));
            Assert.IsFalse(TaskWorkflow.CanSendBack(TaskStatus.Backlog));
            Assert.IsTrue(TaskWorkflow.CanApprove(TaskStatus.Testing));
            Assert.IsFalse(TaskWorkflow.CanApprove(TaskStatus.InProgress));
        }

        [Test]
        public void SessionsMoveTasksThroughTheWorkflow() {
            Assert.AreEqual(TaskStatus.Mockup, TaskWorkflow.StatusWhileRunning(ClaudeMode.Mockup, TaskStatus.Backlog));
            Assert.AreEqual(TaskStatus.MockupReview, TaskWorkflow.StatusWhenClaudeFinishes(ClaudeMode.Mockup, TaskStatus.Mockup));
            Assert.AreEqual(TaskStatus.InProgress, TaskWorkflow.StatusWhileRunning(ClaudeMode.Implement, TaskStatus.MockupReview));
            Assert.AreEqual(TaskStatus.Testing, TaskWorkflow.StatusWhenClaudeFinishes(ClaudeMode.Implement, TaskStatus.InProgress));
            // Feedback on mockups stays in the mockup loop; feedback on a build stays in the build loop.
            Assert.AreEqual(TaskStatus.Mockup, TaskWorkflow.StatusWhileRunning(ClaudeMode.Feedback, TaskStatus.MockupReview));
            Assert.AreEqual(TaskStatus.MockupReview, TaskWorkflow.StatusWhenClaudeFinishes(ClaudeMode.Feedback, TaskStatus.Mockup));
            Assert.AreEqual(TaskStatus.InProgress, TaskWorkflow.StatusWhileRunning(ClaudeMode.Feedback, TaskStatus.Testing));
            Assert.AreEqual(TaskStatus.Testing, TaskWorkflow.StatusWhenClaudeFinishes(ClaudeMode.Feedback, TaskStatus.InProgress));
        }

        [Test]
        public void BriefNamesTaskFileBranchAndFinishStatus() {
            TaskFile task = TaskFile.CreateNew("T-0003", "Recolour HUD", "me");
            task.Path = @"C:\Proj\Tasks\T-0003-recolour-hud.md";
            task.AddFeedback("me", "Too dark", new[] { "Tasks/.media/T-0003/s.png" });
            var context = new BriefContext {
                TaskFilePath = task.Path,
                WorkingDirectory = @"C:\Proj-tasks\T-0003",
                Branch = "task/T-0003",
                ProjectRoot = @"C:\Proj",
                MediaDirectory = @"C:\Proj\Tasks\.media\T-0003",
                LatestFeedback = task.GetFeedback()[0]
            };

            string implement = PromptBuilder.Build(task, ClaudeMode.Implement, TaskStatus.Testing, context);
            StringAssert.Contains("C:/Proj/Tasks/T-0003-recolour-hud.md", implement);
            StringAssert.Contains("task/T-0003", implement);
            StringAssert.Contains("status: testing", implement);
            StringAssert.Contains("Never set `status: done`", implement);
            StringAssert.Contains("interactive", implement);

            string mockup = PromptBuilder.Build(task, ClaudeMode.Mockup, TaskStatus.MockupReview, context);
            StringAssert.Contains("mockups only", mockup);
            StringAssert.Contains("status: mockup-review", mockup);

            string feedback = PromptBuilder.Build(task, ClaudeMode.Feedback, TaskStatus.Testing, context);
            StringAssert.Contains("Too dark", feedback);
            StringAssert.Contains("Tasks/.media/T-0003/s.png", feedback);
        }
    }
}
