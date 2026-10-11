using CQC.Game.Localization;
using UnityEngine.Localization;

namespace CQC.Editor.Localization
{
    /// <summary>For editor tools that build scenes/prefabs: get a reference to UI table text, adding the entry if missing.</summary>
    public static class LocalizedTextAuthoring
    {
        /// <summary>
        /// A reference to the UI entry whose English text is <paramref name="english"/> (reused if one already exists),
        /// otherwise a new entry under <paramref name="key"/>. Edit the wording in the table afterwards, not in the tool.
        /// </summary>
        public static LocalizedString UiEntry(string key, string english)
        {
            var ui = LocalizationTables.Get(TextTables.UI);
            var reference = LocalizationTables.GetOrAdd(ui, LocalizationTables.CleanKeyPart(key), english);
            LocalizationTables.Save(ui);
            return reference;
        }
    }
}
