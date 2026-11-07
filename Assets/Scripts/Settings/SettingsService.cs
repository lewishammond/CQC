using System;
using System.Threading.Tasks;
using UnityEngine;

namespace CQC.Settings
{
    public sealed class SettingsService<T> where T : new()
    {
        private readonly Func<T> defaultFactory;
        private readonly ISettingsStorage storage;
        private readonly string fileName;
        private readonly int version;
        private T values;
        private bool loaded;

        public SettingsService(
            Func<T> defaultFactory = null,
            ISettingsStorage storage = null,
            string fileName = null,
            int version = 0)
        {
            this.defaultFactory = defaultFactory ?? (() => new T());
            this.storage = storage ?? new PersistentDataSettingsStorage();
            this.fileName = string.IsNullOrEmpty(fileName) ? typeof(T).Name + ".xml" : fileName;
            this.version = version > 0 ? version
                : (Attribute.GetCustomAttribute(typeof(T), typeof(SettingsDefinitionAttribute)) as SettingsDefinitionAttribute)?.Version ?? 1;
            SettingsServiceRegistry.Register<T>(SetLocal);
        }

        public bool IsLoaded => loaded;

        /// <summary>Raised after values are loaded or replaced (menu, Editor window, <see cref="Set"/>).</summary>
        public event Action<T> Changed;

        public Task LoadAsync()
        {
            return LoadInternalAsync();
        }

        public async Task SaveToDiskAsync()
        {
            await storage.WriteAsync(fileName, SettingsSerializer.Serialize(values ?? defaultFactory(), version));
        }

        public Task SaveToDisk()
        {
            return SaveToDiskAsync();
        }

        public T GetSettings()
        {
            if (!loaded)
            {
                WarnNotLoaded();
                return defaultFactory();
            }

            return values;
        }

        public TValue Get<TValue>(Func<T, TValue> selector, TValue defaultValue = default)
        {
            if (!loaded)
            {
                WarnNotLoaded();
                return defaultValue;
            }

            return selector(values);
        }

        public void Set(T newValues)
        {
            SettingsServiceRegistry.Apply(newValues);
        }

        private void SetLocal(T newValues)
        {
            values = newValues;
            loaded = true;
            Changed?.Invoke(values);
        }

        private async Task LoadInternalAsync()
        {
            string xml = await storage.ReadAsync(fileName);
            values = SettingsSerializer.Deserialize(xml, defaultFactory(), version);
            loaded = true;
            Changed?.Invoke(values);
        }

        private void WarnNotLoaded()
        {
            UnityEngine.Debug.LogWarning($"Settings '{typeof(T).Name}' was requested before its async load completed. Returning the supplied default value.");
        }
    }
}
