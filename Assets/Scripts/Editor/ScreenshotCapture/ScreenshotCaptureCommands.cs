using UnityEngine;
using System.IO;
using Unity.Pipeline.Commands;

public static class ScreenshotCaptureCommands
{
    [CliCommand("capture_gameview", "Capture the current GameView to temp directory")]
    public static void CaptureGameView()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "CQC_Screenshots");
        Directory.CreateDirectory(tempDir);

        string fileName = $"screenshot_{System.DateTime.Now:yyyy-MM-dd_HH-mm-ss}.png";
        string filePath = Path.Combine(tempDir, fileName);

        ScreenCapture.CaptureScreenshot(filePath, 1);
        Debug.Log($"Screenshot saved to: {filePath}");
    }
}
