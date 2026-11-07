using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;
using UnityEngine;

namespace CQC.Settings
{
    /// <summary>
    /// Colour previews for choice rows. The system that owns a setting registers, by field name, the colours a
    /// value stands for; the menu draws them as small squares beside the value (Colour-blind mode shows the four
    /// player colours of each set).
    /// </summary>
    [AutoStaticsCleanup]
    public static partial class SettingSwatches
    {
        private static readonly Dictionary<string, Action<object, List<Color>>> s_Providers = new();

        public static void Register(string fieldName, Action<object, List<Color>> fill) => s_Providers[fieldName] = fill;

        public static bool Has(string fieldName) => s_Providers.ContainsKey(fieldName);

        /// <summary>Clears <paramref name="into"/> and fills it with the colours for <paramref name="value"/>.</summary>
        public static void Fill(string fieldName, object value, List<Color> into)
        {
            into.Clear();
            if (s_Providers.TryGetValue(fieldName, out var fill))
                fill(value, into);
        }
    }
}
