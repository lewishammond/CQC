using System.IO;
using System.Threading.Tasks;
using UnityEngine;

namespace CQC.Settings
{
    public sealed class PersistentDataSettingsStorage : ISettingsStorage
    {
        public Task<string> ReadAsync(string fileName)
        {
            string path = Path.Combine(Application.persistentDataPath, fileName);
            return Task.Run(() => File.Exists(path) ? File.ReadAllText(path) : null);
        }

        public Task WriteAsync(string fileName, string contents)
        {
            string path = Path.Combine(Application.persistentDataPath, fileName);
            return Task.Run(() =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllText(path, contents);
            });
        }
    }
}
