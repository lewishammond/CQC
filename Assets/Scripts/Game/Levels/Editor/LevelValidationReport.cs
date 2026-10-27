using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace CQC.Game.Levels.Editor
{
    public enum LevelIssueSeverity
    {
        /// <summary>Worth knowing, e.g. props still on placeholder art. Never fails a test.</summary>
        Info = 0,
        /// <summary>Probably wrong but playable.</summary>
        Warning = 1,
        /// <summary>The level can't be played properly until fixed.</summary>
        Error = 2,
    }

    /// <summary>One finding about a level, with the object to select to fix it.</summary>
    public readonly struct LevelIssue
    {
        public readonly LevelIssueSeverity Severity;
        public readonly string Message;
        public readonly Object Context;

        public LevelIssue(LevelIssueSeverity severity, string message, Object context = null)
        {
            Severity = severity;
            Message = message;
            Context = context;
        }

        public override string ToString() => $"[{Severity}] {Message}";
    }

    /// <summary>What <see cref="LevelEditorApi.Validate"/> found. Readable as text for agents and logs.</summary>
    public sealed class LevelValidationReport
    {
        private readonly List<LevelIssue> m_Issues = new();

        public LevelValidationReport(string levelName) => LevelName = levelName;

        public string LevelName { get; }
        public IReadOnlyList<LevelIssue> Issues => m_Issues;
        public bool HasErrors => Count(LevelIssueSeverity.Error) > 0;

        public void Add(LevelIssueSeverity severity, string message, Object context = null) =>
            m_Issues.Add(new LevelIssue(severity, message, context));

        public int Count(LevelIssueSeverity severity)
        {
            int count = 0;
            foreach (LevelIssue issue in m_Issues)
            {
                if (issue.Severity == severity)
                    count++;
            }

            return count;
        }

        public override string ToString()
        {
            var text = new StringBuilder();
            text.Append($"Level '{LevelName}': {Count(LevelIssueSeverity.Error)} errors, " +
                        $"{Count(LevelIssueSeverity.Warning)} warnings, {Count(LevelIssueSeverity.Info)} notes");
            foreach (LevelIssue issue in m_Issues)
                text.Append('\n').Append(issue);
            return text.ToString();
        }
    }
}
