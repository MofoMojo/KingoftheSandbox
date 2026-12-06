using System.Diagnostics;
using System.IO;

namespace KingoftheSandbox.Services;

public static class SandboxLauncherService
{
    public static string GetWindowsSandboxExecutablePath(string? systemDirectory = null)
    {
        var sysDir = systemDirectory ?? Environment.GetFolderPath(Environment.SpecialFolder.System);
        return Path.Combine(sysDir, "WindowsSandbox.exe");
    }

    public static ProcessStartInfo BuildLaunchStartInfo(string wsbFilePath, string? systemDirectory = null)
    {
        if (string.IsNullOrWhiteSpace(wsbFilePath))
            throw new ArgumentException("A .wsb file path is required.", nameof(wsbFilePath));

        var sandboxExe = GetWindowsSandboxExecutablePath(systemDirectory);
        if (File.Exists(sandboxExe))
        {
            return new ProcessStartInfo
            {
                FileName = sandboxExe,
                Arguments = $"\"{wsbFilePath}\"",
                UseShellExecute = false
            };
        }

        return new ProcessStartInfo
        {
            FileName = wsbFilePath,
            UseShellExecute = true
        };
    }

    public static void Launch(string wsbFilePath)
    {
        var startInfo = BuildLaunchStartInfo(wsbFilePath);
        Process.Start(startInfo);
    }
}
