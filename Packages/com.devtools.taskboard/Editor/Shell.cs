using System;
using System.Diagnostics;
using System.Text;

namespace DevTools.TaskBoard {
    /// <summary>Small synchronous process helpers for quick git commands.</summary>
    public static class Shell {
        public static int Run(string file, string arguments, string workingDirectory, out string output, int timeoutMs = 60000) {
            var startInfo = new ProcessStartInfo(file, arguments) {
                WorkingDirectory = workingDirectory,
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8,
                StandardErrorEncoding = Encoding.UTF8
            };
            try {
                using var process = Process.Start(startInfo);
                if (process == null) {
                    output = $"Could not start {file}";
                    return -1;
                }
                var stdout = process.StandardOutput.ReadToEndAsync();
                var stderr = process.StandardError.ReadToEndAsync();
                if (!process.WaitForExit(timeoutMs)) {
                    try { process.Kill(); } catch (InvalidOperationException) { }
                    output = $"{file} {arguments} timed out";
                    return -1;
                }
                output = (stdout.Result + stderr.Result).Trim();
                return process.ExitCode;
            } catch (System.ComponentModel.Win32Exception exception) {
                output = $"Could not start {file}: {exception.Message}";
                return -1;
            }
        }

        public static int Git(string arguments, string workingDirectory, out string output) =>
            Run("git", arguments, workingDirectory, out output);

        public static string Quote(string value) => "\"" + (value ?? "").Replace("\"", "\\\"") + "\"";

        public static bool IsProcessAlive(int pid) {
            if (pid <= 0) return false;
            try {
                using var process = Process.GetProcessById(pid);
                return !process.HasExited;
            } catch (ArgumentException) {
                return false;
            } catch (InvalidOperationException) {
                return false;
            }
        }

        public static void KillTree(int pid) {
            if (pid <= 0) return;
            if (Environment.OSVersion.Platform == PlatformID.Win32NT) {
                Run("taskkill", $"/T /F /PID {pid}", Environment.CurrentDirectory, out _);
            } else {
                Run("pkill", $"-TERM -P {pid}", Environment.CurrentDirectory, out _);
                Run("kill", $"-TERM {pid}", Environment.CurrentDirectory, out _);
            }
        }
    }
}
