using System;
using System.Collections.Generic;
using UnityEngine;

namespace CQC.Game.Audio.Editor
{
    [CreateAssetMenu(fileName = "SplitScreenAudioAuditSettings", menuName = "CQC/Audio/Split Screen Audit Settings", order = -880)]
    public sealed class SplitScreenAudioAuditSettings : ScriptableObject
    {
        [Serializable]
        public sealed class ExceptionEntry
        {
            public string assetPath;
            public string hierarchyPath;
            [TextArea] public string reason;
        }

        [SerializeField] private List<ExceptionEntry> exceptions = new();

        public IReadOnlyList<ExceptionEntry> Exceptions => exceptions;

        public bool ContainsException(string assetPath, string hierarchyPath)
        {
            foreach (var entry in exceptions)
            {
                if (entry != null &&
                    string.Equals(entry.assetPath, assetPath, StringComparison.Ordinal) &&
                    string.Equals(entry.hierarchyPath, hierarchyPath, StringComparison.Ordinal))
                {
                    return true;
                }
            }

            return false;
        }

        public IEnumerable<ExceptionEntry> GetEntriesMissingReasons()
        {
            foreach (var entry in exceptions)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.reason))
                    yield return entry;
            }
        }
    }
}
