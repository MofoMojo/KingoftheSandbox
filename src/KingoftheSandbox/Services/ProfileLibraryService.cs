using System.IO;
using Microsoft.Win32;

namespace KingoftheSandbox.Services;

public sealed record SavedProfileInfo(
    string Name,
    string FilePath,
    DateTime LastModified,
    long SizeBytes,
    string QuickPreview);

public static class ProfileLibraryService
{
    private const string ExplorerShellKey = @"Software\Classes\SystemFileAssociations\.wsb\shell\EditInKingoftheSandbox";

    public static string GetDefaultProfilesDirectory()
    {
        var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        return Path.Combine(appData, "KingoftheSandbox", "Profiles");
    }

    public static List<SavedProfileInfo> ListProfiles(string? directory = null)
    {
        var dir = directory ?? GetDefaultProfilesDirectory();
        if (!Directory.Exists(dir))
            return [];

        var results = new List<SavedProfileInfo>();
        foreach (var file in Directory.GetFiles(dir, "*.wsb").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            var info = new FileInfo(file);
            var preview = BuildQuickPreview(file);
            results.Add(new SavedProfileInfo(
                Name: Path.GetFileNameWithoutExtension(file),
                FilePath: file,
                LastModified: info.LastWriteTime,
                SizeBytes: info.Length,
                QuickPreview: preview));
        }

        return results;
    }

    public static string SaveProfile(string profileName, string xmlContent, string? directory = null)
    {
        if (string.IsNullOrWhiteSpace(profileName))
            throw new ArgumentException("Profile name cannot be empty.", nameof(profileName));

        var sanitized = SanitizeFileName(profileName.Trim());
        if (string.IsNullOrWhiteSpace(sanitized))
            throw new ArgumentException("Profile name contains only invalid characters.", nameof(profileName));

        var dir = directory ?? GetDefaultProfilesDirectory();
        Directory.CreateDirectory(dir);

        var filePath = Path.Combine(dir, sanitized.EndsWith(".wsb", StringComparison.OrdinalIgnoreCase)
            ? sanitized
            : sanitized + ".wsb");

        File.WriteAllText(filePath, xmlContent);
        return filePath;
    }

    public static string DuplicateProfile(string sourcePath, string? directory = null)
    {
        if (!File.Exists(sourcePath))
            throw new FileNotFoundException("Source profile was not found.", sourcePath);

        var dir = directory ?? Path.GetDirectoryName(sourcePath) ?? GetDefaultProfilesDirectory();
        var baseName = Path.GetFileNameWithoutExtension(sourcePath);

        var index = 1;
        string targetPath;
        do
        {
            targetPath = Path.Combine(dir, $"{baseName} (Copy{(index > 1 ? $" {index}" : "")}).wsb");
            index++;
        } while (File.Exists(targetPath));

        File.Copy(sourcePath, targetPath);
        return targetPath;
    }

    public static void DeleteProfile(string filePath)
    {
        if (File.Exists(filePath))
            File.Delete(filePath);
    }

    public static bool IsExplorerContextMenuRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(ExplorerShellKey + @"\command", writable: false);
        return key?.GetValue(null) is string cmd && !string.IsNullOrWhiteSpace(cmd);
    }

    public static void RegisterExplorerContextMenu(string exePath)
    {
        if (string.IsNullOrWhiteSpace(exePath))
            throw new ArgumentException("Executable path is required.", nameof(exePath));

        using var shellKey = Registry.CurrentUser.CreateSubKey(ExplorerShellKey, writable: true)
            ?? throw new InvalidOperationException("Failed to create HKCU shell key.");
        shellKey.SetValue(null, "Edit in KingoftheSandbox");
        shellKey.SetValue("Icon", $"\"{exePath}\",0");

        using var cmdKey = shellKey.CreateSubKey("command", writable: true)
            ?? throw new InvalidOperationException("Failed to create HKCU shell command key.");
        cmdKey.SetValue(null, $"\"{exePath}\" \"%1\"");
    }

    public static void UnregisterExplorerContextMenu()
    {
        Registry.CurrentUser.DeleteSubKeyTree(ExplorerShellKey, throwOnMissingSubKey: false);
    }

    private static string SanitizeFileName(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var chars = name.Select(c => invalid.Contains(c) ? '_' : c).ToArray();
        return new string(chars).Trim();
    }

    private static string BuildQuickPreview(string filePath)
    {
        try
        {
            var xml = File.ReadAllText(filePath);
            var config = WsbSerializer.Deserialize(xml);
            var summary = WsbSerializer.BuildReadableSummary(config);
            return $"Memory: {summary.MemorySummary} | Folders: {summary.MappedFoldersSummary} | Logon: {summary.LogonCommandSummary}";
        }
        catch
        {
            return "(Unable to parse .wsb preview)";
        }
    }
}
