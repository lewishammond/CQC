using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using UnityEditor;
using UnityEngine;

namespace Wireframe
{
    [Wiki(nameof(BumpVersionNumber), "actions",
        "Increments the Unity version number (Player Settings > Version) before the build. Add it to the task's Actions (not a build config's post-upload actions) with the On Task Started trigger.")]
    [UploadAction("Bump Version Number")]
    public partial class BumpVersionNumber : AUploadAction
    {
        public enum VersionPart
        {
            Major,
            Minor,
            Patch,
        }

        [Wiki("Part", "Which part of major.minor.patch to increment. Lower parts reset to 0.", 1)]
        private VersionPart m_part = VersionPart.Patch;

        public BumpVersionNumber() : base()
        {
            // Required for reflection
        }

        public override Task<bool> Execute(UploadTaskReport.StepResult stepResult)
        {
            string current = PlayerSettings.bundleVersion;
            if (!TryBump(current, m_part, out string next))
            {
                stepResult.SetFailed($"Version '{current}' is not in major.minor.patch format.");
                return Task.FromResult(false);
            }

            PlayerSettings.bundleVersion = next;
            AssetDatabase.SaveAssets();
            stepResult.AddLog($"Version bumped {current} -> {next}");
            return Task.FromResult(true);
        }

        public override void TryGetErrors(List<GUIContent> errors)
        {
            base.TryGetErrors(errors);

            string current = PlayerSettings.bundleVersion;
            if (!TryBump(current, m_part, out _))
            {
                errors.Add(new GUIContent($"Version '{current}' is not in major.minor.patch format"));
            }
        }

        public static bool TryBump(string version, VersionPart part, out string result)
        {
            result = null;
            if (string.IsNullOrWhiteSpace(version))
            {
                return false;
            }

            string[] pieces = version.Trim().Split('.');
            if (pieces.Length > 3)
            {
                return false;
            }

            int[] numbers = new int[3];
            for (int i = 0; i < pieces.Length; i++)
            {
                if (!int.TryParse(pieces[i], out numbers[i]) || numbers[i] < 0)
                {
                    return false;
                }
            }

            int index = (int)part;
            numbers[index]++;
            for (int i = index + 1; i < numbers.Length; i++)
            {
                numbers[i] = 0;
            }

            result = $"{numbers[0]}.{numbers[1]}.{numbers[2]}";
            return true;
        }

        public override Dictionary<string, object> Serialize()
        {
            return new Dictionary<string, object>
            {
                { "part", m_part.ToString() }
            };
        }

        public override void Deserialize(Dictionary<string, object> data)
        {
            m_part = data.TryGetValue("part", out object part) && Enum.TryParse(part as string, out VersionPart parsed)
                ? parsed
                : VersionPart.Patch;
        }
    }
}
