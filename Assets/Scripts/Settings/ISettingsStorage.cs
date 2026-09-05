using System.Threading.Tasks;

namespace CQC.Settings
{
    public interface ISettingsStorage
    {
        Task<string> ReadAsync(string fileName);
        Task WriteAsync(string fileName, string contents);
    }
}
