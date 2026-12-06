using System.Diagnostics;
using System.IO;
using System.Text;
using System.Text.Json;

namespace KingoftheSandbox.Services;

public sealed record RunningSandboxInfo(
    string Id,
    string IpAddress);

public sealed record WsbCliCommandResult(
    int ExitCode,
    string StandardOutput,
    string StandardError)
{
    public bool Succeeded => ExitCode == 0;
    public string CombinedOutput
    {
        get
        {
            var sb = new StringBuilder();
            if (!string.IsNullOrWhiteSpace(StandardOutput)) sb.AppendLine(StandardOutput.TrimEnd());
            if (!string.IsNullOrWhiteSpace(StandardError)) sb.AppendLine(StandardError.TrimEnd());
            return sb.ToString().Trim();
        }
    }
}

public static class WsbCliService
{
    public static string? FindWsbExecutable()
    {
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var windowsAppsCandidate = Path.Combine(localAppData, "Microsoft", "WindowsApps", "wsb.exe");
        if (File.Exists(windowsAppsCandidate))
            return windowsAppsCandidate;

        var pathEnv = Environment.GetEnvironmentVariable("PATH") ?? string.Empty;
        foreach (var dir in pathEnv.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var candidate = Path.Combine(dir.Trim(), "wsb.exe");
            if (File.Exists(candidate))
                return candidate;
        }

        return null;
    }

    public static bool IsAvailable() => FindWsbExecutable() is not null;

    public static List<string> ParseListJson(string json)
    {
        var ids = new List<string>();
        if (string.IsNullOrWhiteSpace(json))
            return ids;

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("WindowsSandboxEnvironments", out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            foreach (var item in arr.EnumerateArray())
            {
                if (item.TryGetProperty("Id", out var idProp) && idProp.ValueKind == JsonValueKind.String)
                {
                    var id = idProp.GetString();
                    if (!string.IsNullOrWhiteSpace(id))
                        ids.Add(id);
                }
            }
        }

        return ids;
    }

    public static string ParseIpJson(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            return "(Unavailable)";

        using var doc = JsonDocument.Parse(json);
        if (doc.RootElement.TryGetProperty("Networks", out var arr) &&
            arr.ValueKind == JsonValueKind.Array)
        {
            var ips = new List<string>();
            foreach (var item in arr.EnumerateArray())
            {
                if (item.TryGetProperty("IpV4Address", out var ipProp) && ipProp.ValueKind == JsonValueKind.String)
                {
                    var ip = ipProp.GetString();
                    if (!string.IsNullOrWhiteSpace(ip))
                        ips.Add(ip);
                }
            }
            if (ips.Count > 0)
                return string.Join(", ", ips);
        }

        return "(No Network / Disabled)";
    }

    public static async Task<List<RunningSandboxInfo>> ListRunningSandboxesAsync(CancellationToken ct = default)
    {
        var listResult = await RunWsbAsync(["list", "--raw"], ct);
        if (!listResult.Succeeded)
            throw new InvalidOperationException(string.IsNullOrWhiteSpace(listResult.CombinedOutput)
                ? $"wsb list exited with code {listResult.ExitCode}."
                : listResult.CombinedOutput);

        var ids = ParseListJson(listResult.StandardOutput);
        var results = new List<RunningSandboxInfo>();

        foreach (var id in ids)
        {
            var ipText = "(Unavailable)";
            try
            {
                var ipResult = await RunWsbAsync(["ip", "--id", id, "--raw"], ct);
                if (ipResult.Succeeded && !string.IsNullOrWhiteSpace(ipResult.StandardOutput))
                {
                    ipText = ParseIpJson(ipResult.StandardOutput);
                }
            }
            catch
            {
                ipText = "(No Network / Unavailable)";
            }

            results.Add(new RunningSandboxInfo(id, ipText));
        }

        return results;
    }

    public static Task<WsbCliCommandResult> ConnectAsync(string sandboxId, CancellationToken ct = default) =>
        RunWsbAsync(["connect", "--id", sandboxId], ct);

    public static Task<WsbCliCommandResult> StopAsync(string sandboxId, CancellationToken ct = default) =>
        RunWsbAsync(["stop", "--id", sandboxId], ct);

    public static Task<WsbCliCommandResult> ShareFolderAsync(
        string sandboxId,
        string hostPath,
        string? sandboxPath,
        bool allowWrite,
        CancellationToken ct = default)
    {
        var args = new List<string> { "share", "--id", sandboxId, "-f", hostPath };
        if (!string.IsNullOrWhiteSpace(sandboxPath))
        {
            args.Add("-s");
            args.Add(sandboxPath.Trim());
        }
        if (allowWrite)
        {
            args.Add("-w");
        }
        return RunWsbAsync(args, ct);
    }

    public static Task<WsbCliCommandResult> ExecuteCommandAsync(
        string sandboxId,
        string command,
        string runAs,
        string? workingDirectory = null,
        CancellationToken ct = default)
    {
        var args = new List<string> { "exec", "--id", sandboxId, "-c", command, "-r", runAs };
        if (!string.IsNullOrWhiteSpace(workingDirectory))
        {
            args.Add("-d");
            args.Add(workingDirectory.Trim());
        }
        return RunWsbAsync(args, ct);
    }

    private static async Task<WsbCliCommandResult> RunWsbAsync(IEnumerable<string> args, CancellationToken ct)
    {
        var exe = FindWsbExecutable()
            ?? throw new FileNotFoundException("wsb.exe (Windows 11 24H2+ Windows Sandbox CLI) was not found on this machine.");

        var psi = new ProcessStartInfo
        {
            FileName = exe,
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true
        };

        foreach (var arg in args)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = Process.Start(psi)
            ?? throw new InvalidOperationException("Failed to start wsb.exe process.");

        var stdoutTask = process.StandardOutput.ReadToEndAsync(ct);
        var stderrTask = process.StandardError.ReadToEndAsync(ct);

        await process.WaitForExitAsync(ct);

        return new WsbCliCommandResult(
            process.ExitCode,
            await stdoutTask,
            await stderrTask);
    }
}
