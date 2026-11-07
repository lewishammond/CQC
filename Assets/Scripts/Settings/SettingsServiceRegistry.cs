using System;
using System.Collections.Generic;
using Unity.Scripting.LifecycleManagement;

namespace CQC.Settings
{
    [AutoStaticsCleanup]
    public static partial class SettingsServiceRegistry
    {
        private static readonly Dictionary<Type, List<Action<object>>> services = new Dictionary<Type, List<Action<object>>>();

        public static void Register<T>(Action<T> apply)
        {
            if (!services.TryGetValue(typeof(T), out var callbacks))
            {
                callbacks = new List<Action<object>>();
                services.Add(typeof(T), callbacks);
            }

            callbacks.Add(value => apply((T)value));
        }

        public static void Apply<T>(T values)
        {
            if (!services.TryGetValue(typeof(T), out var callbacks)) return;

            foreach (var callback in callbacks.ToArray())
            {
                callback(values);
            }
        }
    }
}
