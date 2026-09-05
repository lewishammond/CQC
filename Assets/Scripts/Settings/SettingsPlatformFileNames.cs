using System.IO;

namespace CQC.Settings
{
    public static class SettingsPlatformFileNames
    {
        public const string DefaultFileName = "DefaultSettings.XML";

        public static string ForPlatform(string platform)
        {
            return "DefaultSettings." + platform + ".XML";
        }

        public static string GetFileName(string directory, string platform)
        {
            return Path.Combine(directory, string.IsNullOrEmpty(platform) ? DefaultFileName : ForPlatform(platform));
        }
    }
}
