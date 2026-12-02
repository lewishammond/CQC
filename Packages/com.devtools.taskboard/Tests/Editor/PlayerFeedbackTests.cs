using System.IO;
using NUnit.Framework;

namespace DevTools.TaskBoard.Tests {
    public sealed class WorktreeChoiceTests {
        [Test]
        public void TaskChoiceOverridesProjectDefault() {
            TaskFile task = TaskFile.CreateNew("T-0001", "A", "me");
            var off = new TaskBoardConfig { useWorktrees = false };
            var on = new TaskBoardConfig { useWorktrees = true };
            Assert.IsFalse(TaskWorkflow.UsesWorktree(task, off));
            Assert.IsTrue(TaskWorkflow.UsesWorktree(task, on));
            task.Worktree = "yes";
            Assert.IsTrue(TaskWorkflow.UsesWorktree(task, off));
            task.Worktree = "no";
            Assert.IsFalse(TaskWorkflow.UsesWorktree(task, on));
        }

        [Test]
        public void WorktreesAreOffByDefault() {
            Assert.IsFalse(new TaskBoardConfig().useWorktrees);
        }

        [Test]
        public void BriefWithoutBranchSaysMainCheckout() {
            TaskFile task = TaskFile.CreateNew("T-0002", "B", "me");
            task.Path = "C:/Proj/Tasks/T-0002-b.md";
            string brief = PromptBuilder.Build(task, ClaudeMode.Implement, TaskStatus.Testing, new BriefContext {
                TaskFilePath = task.Path,
                WorkingDirectory = "C:/Proj",
                Branch = "",
                ProjectRoot = "C:/Proj",
                MediaDirectory = "C:/Proj/Tasks/.media/T-0002"
            });
            StringAssert.Contains("main checkout", brief);
            StringAssert.DoesNotContain("git worktree", brief);
        }
    }

    public sealed class PlayerFeedbackTests {
        string tasksDir;

        [SetUp]
        public void SetUp() {
            tasksDir = Path.Combine(Path.GetTempPath(), "TaskBoardFeedbackTests-" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(tasksDir);
        }

        [TearDown]
        public void TearDown() {
            if (Directory.Exists(tasksDir)) Directory.Delete(tasksDir, true);
        }

        [Test]
        public void CreateStoresNewItemWithMessageAndMetadata() {
            var repository = new PlayerFeedbackRepository(tasksDir);
            PlayerFeedbackItem item = repository.Create("Discord", "Kestrel", "2026-12-01", "Boost feels weak\nAlso the map is dark", null);

            Assert.AreEqual("F-0001", item.Id);
            PlayerFeedbackItem reloaded = repository.Find("F-0001");
            Assert.AreEqual(PlayerFeedbackState.New, reloaded.State);
            Assert.AreEqual("Discord", reloaded.Source);
            Assert.AreEqual("Kestrel", reloaded.Player);
            Assert.AreEqual("2026-12-01", reloaded.Received);
            Assert.AreEqual("Boost feels weak\nAlso the map is dark", reloaded.Message);
            Assert.AreEqual("Boost feels weak", reloaded.Summary);
            Assert.AreEqual("F-0002", repository.Create("Steam", "", "", "Second", null).Id);
        }

        [Test]
        public void TriageResultIsReadBack() {
            var repository = new PlayerFeedbackRepository(tasksDir);
            repository.Create("Discord", "A", "", "Text", null);

            // What Claude writes during triage.
            string path = Directory.GetFiles(repository.Directory)[0];
            string text = File.ReadAllText(path)
                .Replace("status: new", "status: triaged")
                .Replace("tasks: \n", "tasks: T-0004, T-0007\n");
            File.WriteAllText(path, text + "\nMerged into the boost tuning task.\n");

            PlayerFeedbackItem item = repository.Find("F-0001");
            Assert.AreEqual(PlayerFeedbackState.Triaged, item.State);
            CollectionAssert.AreEqual(new[] { "T-0004", "T-0007" }, item.LinkedTasks);
            Assert.AreEqual("Text", item.Message);
        }

        [Test]
        public void TaskRepositoryIgnoresFeedbackFolder() {
            new PlayerFeedbackRepository(tasksDir).Create("Discord", "A", "", "Text", null);
            Assert.AreEqual(0, new TaskRepository(tasksDir).LoadAll().Count);
        }

        [Test]
        public void TriageBriefListsItemsAndRequiresAgreement() {
            string brief = PromptBuilder.BuildTriage(new[] { @"C:\Proj\Tasks\Feedback\F-0001-x.md" }, "C:/Proj/Tasks",
                "C:/Proj/Tasks/Feedback", "T", "C:/Proj", "");
            StringAssert.Contains("C:/Proj/Tasks/Feedback/F-0001-x.md", brief);
            StringAssert.Contains("Wait for the user's go-ahead", brief);
            StringAssert.Contains("from: F-0001", brief);
            StringAssert.Contains("status: triaged", brief);
            StringAssert.Contains("Don't change any game code", brief);
        }
    }
}
