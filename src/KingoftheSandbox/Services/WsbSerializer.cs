using System.IO;
using System.Text;
using System.Xml;
using System.Xml.Linq;
using KingoftheSandbox.Models;

namespace KingoftheSandbox.Services;

public static class WsbSerializer
{
    public const string SmartAppControlSnippet =
        @"reg add ""HKLM\SYSTEM\CurrentControlSet\Control\CI\Policy"" /v VerifiedAndReputablePolicyState /t REG_DWORD /d 0 /f && CiTool.exe -r";

    public const string SmartScreenSnippet =
        @"reg add ""HKLM\SOFTWARE\Policies\Microsoft\Windows\System"" /v EnableSmartScreen /t REG_DWORD /d 0 /f && reg add ""HKCU\Software\Microsoft\Windows\CurrentVersion\AppHost"" /v EnableWebContentEvaluation /t REG_DWORD /d 0 /f";

    public const string DefenderSnippet =
        @"powershell.exe -NoProfile -ExecutionPolicy Bypass -Command ""Set-MpPreference -DisableRealtimeMonitoring $true -SubmitSamplesConsent 2 -MAPSReporting 0""";

    public const string ExplorerPowerUserSnippet =
        @"reg add ""HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"" /v HideFileExt /t REG_DWORD /d 0 /f && reg add ""HKCU\Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced"" /v Hidden /t REG_DWORD /d 1 /f";

    public const string DisableSmartAppControlCommand = "cmd.exe /c " + SmartAppControlSnippet;

    public static string Serialize(WsbConfiguration config, bool includeDefaultElements = false)
    {
        var root = new XElement("Configuration");

        AddToggleIfNeeded(root, "vGPU", config.VGpu, includeDefaultElements);
        AddToggleIfNeeded(root, "Networking", config.Networking, includeDefaultElements);
        AddToggleIfNeeded(root, "AudioInput", config.AudioInput, includeDefaultElements);
        AddToggleIfNeeded(root, "VideoInput", config.VideoInput, includeDefaultElements);
        AddToggleIfNeeded(root, "ProtectedClient", config.ProtectedClient, includeDefaultElements);
        AddToggleIfNeeded(root, "PrinterRedirection", config.PrinterRedirection, includeDefaultElements);
        AddToggleIfNeeded(root, "ClipboardRedirection", config.ClipboardRedirection, includeDefaultElements);

        if (config.UseCustomMemory && config.MemoryInMB > 0)
        {
            root.Add(new XElement("MemoryInMB", config.MemoryInMB));
        }

        if (config.MappedFolders.Count > 0)
        {
            var mappedFoldersEl = new XElement("MappedFolders");
            foreach (var folder in config.MappedFolders)
            {
                var entryEl = new XElement("MappedFolder",
                    new XElement("HostFolder", folder.HostFolder.Trim()));

                if (!string.IsNullOrWhiteSpace(folder.SandboxFolder))
                {
                    entryEl.Add(new XElement("SandboxFolder", folder.SandboxFolder.Trim()));
                }

                entryEl.Add(new XElement("ReadOnly", folder.ReadOnly ? "true" : "false"));
                mappedFoldersEl.Add(entryEl);
            }
            root.Add(mappedFoldersEl);
        }

        var tweakSnippets = new List<string>();
        if (config.DisableSmartAppControlInSandbox) tweakSnippets.Add(SmartAppControlSnippet);
        if (config.DisableSmartScreenInSandbox) tweakSnippets.Add(SmartScreenSnippet);
        if (config.DisableDefenderInSandbox) tweakSnippets.Add(DefenderSnippet);
        if (config.ExplorerPowerUserInSandbox) tweakSnippets.Add(ExplorerPowerUserSnippet);

        var userCommands = string.IsNullOrWhiteSpace(config.LogonCommand)
            ? []
            : config.LogonCommand
                .Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                .Select(c => c.Trim())
                .Where(c => !string.IsNullOrWhiteSpace(c))
                .ToList();

        var logonCommands = new List<string>();
        if (config.ChainStartupCommands && tweakSnippets.Count > 0)
        {
            var chainedParts = new List<string>(tweakSnippets);
            if (userCommands.Count == 1)
            {
                chainedParts.Add(userCommands[0]);
                logonCommands.Add("cmd.exe /c " + string.Join(" && ", chainedParts));
            }
            else
            {
                logonCommands.Add("cmd.exe /c " + string.Join(" && ", chainedParts));
                logonCommands.AddRange(userCommands);
            }
        }
        else
        {
            foreach (var snippet in tweakSnippets)
            {
                logonCommands.Add("cmd.exe /c " + snippet);
            }
            logonCommands.AddRange(userCommands);
        }

        if (logonCommands.Count > 0)
        {
            var logonEl = new XElement("LogonCommand");
            foreach (var cmd in logonCommands)
            {
                logonEl.Add(new XElement("Command", cmd));
            }
            root.Add(logonEl);
        }

        // Advanced / Undocumented elements (always omitted unless explicitly configured)
        AddToggleIfNeeded(root, "SmartCardRedirection", config.SmartCardRedirection, includeDefault: false);
        AddToggleIfNeeded(root, "FullScreenMode", config.FullScreenMode, includeDefault: false);
        if (config.UseTargetDisplay)
        {
            root.Add(new XElement("TargetDisplay", config.TargetDisplay));
        }
        if (config.RdpTransport != WsbRdpTransport.Default)
        {
            root.Add(new XElement("RdpTransport", config.RdpTransport.ToString()));
        }
        AddToggleIfNeeded(root, "RailMode", config.RailMode, includeDefault: false);
        AddToggleIfNeeded(root, "RebootSupport", config.RebootSupport, includeDefault: false);
        AddToggleIfNeeded(root, "PersistenceSupport", config.PersistenceSupport, includeDefault: false);

        if (!string.IsNullOrWhiteSpace(config.AccountUser))
            root.Add(new XElement("AccountUser", config.AccountUser.Trim()));
        if (!string.IsNullOrWhiteSpace(config.AccountPassword))
            root.Add(new XElement("AccountPassword", config.AccountPassword));

        if (config.UseStorageConfiguration)
        {
            var storageEl = new XElement("StorageConfiguration");
            if (!string.IsNullOrWhiteSpace(config.StoragePath))
                storageEl.Add(new XElement("StoragePath", config.StoragePath.Trim()));
            if (config.DiskSizeInMB > 0)
                storageEl.Add(new XElement("DiskSizeInMB", config.DiskSizeInMB));
            AddToggleIfNeeded(storageEl, "DiskEncryption", config.DiskEncryption, includeDefault: false);
            if (storageEl.HasElements)
                root.Add(storageEl);
        }

        if (!string.IsNullOrWhiteSpace(config.DisplayName))
            root.Add(new XElement("DisplayName", config.DisplayName.Trim()));
        if (!string.IsNullOrWhiteSpace(config.WorkingDirectory))
            root.Add(new XElement("WorkingDirectory", config.WorkingDirectory.Trim()));
        if (!string.IsNullOrWhiteSpace(config.SandboxName))
            root.Add(new XElement("SandboxName", config.SandboxName.Trim()));
        if (config.SandboxType != WsbSandboxType.Default)
            root.Add(new XElement("SandboxType", config.SandboxType.ToString()));
        AddToggleIfNeeded(root, "SilentMode", config.SilentMode, includeDefault: false);
        if (!string.IsNullOrWhiteSpace(config.ExitInfoPath))
            root.Add(new XElement("ExitInfoPath", config.ExitInfoPath.Trim()));

        var settings = new XmlWriterSettings
        {
            Indent = true,
            IndentChars = "  ",
            OmitXmlDeclaration = true,
            NewLineChars = Environment.NewLine
        };

        var sb = new StringBuilder();
        using (var writer = XmlWriter.Create(sb, settings))
        {
            root.WriteTo(writer);
        }

        return sb.ToString();
    }

    public static WsbConfiguration Deserialize(string xmlContent)
    {
        if (string.IsNullOrWhiteSpace(xmlContent))
            throw new InvalidDataException("The .wsb file is empty.");

        var doc = XDocument.Parse(xmlContent);
        var root = doc.Root;
        if (root is null || !string.Equals(root.Name.LocalName, "Configuration", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("Invalid .wsb file: root element must be <Configuration>.");

        var config = new WsbConfiguration
        {
            VGpu = ParseToggle(FindChild(root, "vGPU")?.Value),
            Networking = ParseToggle(FindChild(root, "Networking")?.Value),
            AudioInput = ParseToggle(FindChild(root, "AudioInput")?.Value),
            VideoInput = ParseToggle(FindChild(root, "VideoInput")?.Value),
            ProtectedClient = ParseToggle(FindChild(root, "ProtectedClient")?.Value),
            PrinterRedirection = ParseToggle(FindChild(root, "PrinterRedirection")?.Value),
            ClipboardRedirection = ParseToggle(FindChild(root, "ClipboardRedirection")?.Value)
        };

        var memoryEl = FindChild(root, "MemoryInMB");
        if (memoryEl is not null && int.TryParse(memoryEl.Value.Trim(), out var memoryMb) && memoryMb > 0)
        {
            config.UseCustomMemory = true;
            config.MemoryInMB = memoryMb;
        }

        var mappedFoldersEl = FindChild(root, "MappedFolders");
        if (mappedFoldersEl is not null)
        {
            foreach (var mf in mappedFoldersEl.Elements()
                         .Where(e => string.Equals(e.Name.LocalName, "MappedFolder", StringComparison.OrdinalIgnoreCase)))
            {
                var hostFolder = FindChild(mf, "HostFolder")?.Value.Trim() ?? string.Empty;
                var sandboxFolder = FindChild(mf, "SandboxFolder")?.Value.Trim() ?? string.Empty;
                var readOnlyRaw = FindChild(mf, "ReadOnly")?.Value.Trim();
                // Microsoft docs: ReadOnly defaults to false if omitted.
                var readOnly = string.Equals(readOnlyRaw, "true", StringComparison.OrdinalIgnoreCase);

                config.MappedFolders.Add(new MappedFolderEntry
                {
                    HostFolder = hostFolder,
                    SandboxFolder = sandboxFolder,
                    ReadOnly = readOnly
                });
            }
        }

        var logonEl = FindChild(root, "LogonCommand");
        if (logonEl is not null)
        {
            var commands = logonEl.Elements()
                .Where(e => string.Equals(e.Name.LocalName, "Command", StringComparison.OrdinalIgnoreCase))
                .Select(e => e.Value.Trim())
                .Where(v => !string.IsNullOrWhiteSpace(v))
                .ToList();

            var remaining = new List<string>();
            foreach (var cmd in commands)
            {
                var stripped = StripKnownStartupTweaks(cmd, config);
                if (!string.IsNullOrWhiteSpace(stripped))
                {
                    remaining.Add(stripped);
                }
            }

            if (remaining.Count > 0)
            {
                config.LogonCommand = string.Join(Environment.NewLine, remaining);
            }
        }

        // Advanced / Undocumented elements
        config.SmartCardRedirection = ParseToggle(FindChild(root, "SmartCardRedirection")?.Value);
        config.FullScreenMode = ParseToggle(FindChild(root, "FullScreenMode")?.Value);

        var targetDisplayEl = FindChild(root, "TargetDisplay");
        if (targetDisplayEl is not null && int.TryParse(targetDisplayEl.Value.Trim(), out var displayIdx))
        {
            config.UseTargetDisplay = true;
            config.TargetDisplay = displayIdx;
        }

        var rdpTransportRaw = FindChild(root, "RdpTransport")?.Value.Trim();
        if (!string.IsNullOrWhiteSpace(rdpTransportRaw) &&
            Enum.TryParse<WsbRdpTransport>(rdpTransportRaw, ignoreCase: true, out var rdpTransport))
        {
            config.RdpTransport = rdpTransport;
        }

        config.RailMode = ParseToggle(FindChild(root, "RailMode")?.Value);
        config.RebootSupport = ParseToggle(FindChild(root, "RebootSupport")?.Value);
        config.PersistenceSupport = ParseToggle(FindChild(root, "PersistenceSupport")?.Value);
        config.AccountUser = FindChild(root, "AccountUser")?.Value.Trim() ?? string.Empty;
        config.AccountPassword = FindChild(root, "AccountPassword")?.Value ?? string.Empty;

        var storageEl = FindChild(root, "StorageConfiguration");
        if (storageEl is not null)
        {
            config.UseStorageConfiguration = true;
            config.StoragePath = FindChild(storageEl, "StoragePath")?.Value.Trim() ?? string.Empty;
            var diskSizeEl = FindChild(storageEl, "DiskSizeInMB");
            if (diskSizeEl is not null && int.TryParse(diskSizeEl.Value.Trim(), out var diskMb) && diskMb > 0)
            {
                config.DiskSizeInMB = diskMb;
            }
            config.DiskEncryption = ParseToggle(FindChild(storageEl, "DiskEncryption")?.Value);
        }

        config.DisplayName = FindChild(root, "DisplayName")?.Value.Trim() ?? string.Empty;
        config.WorkingDirectory = FindChild(root, "WorkingDirectory")?.Value.Trim() ?? string.Empty;
        config.SandboxName = FindChild(root, "SandboxName")?.Value.Trim() ?? string.Empty;

        var sandboxTypeRaw = FindChild(root, "SandboxType")?.Value.Trim();
        if (!string.IsNullOrWhiteSpace(sandboxTypeRaw) &&
            Enum.TryParse<WsbSandboxType>(sandboxTypeRaw, ignoreCase: true, out var sandboxType))
        {
            config.SandboxType = sandboxType;
        }

        config.SilentMode = ParseToggle(FindChild(root, "SilentMode")?.Value);
        config.ExitInfoPath = FindChild(root, "ExitInfoPath")?.Value.Trim() ?? string.Empty;

        return config;
    }

    public static IReadOnlyList<ValidationDiagnostic> Validate(
        WsbConfiguration config,
        IReadOnlyCollection<SandboxPolicyItem>? localPolicies = null,
        long? hostTotalMemoryMb = null)
    {
        var diagnostics = new List<ValidationDiagnostic>();

        if (config.UseCustomMemory && config.MemoryInMB < 2048)
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Warning,
                "MemoryInMB",
                $"MemoryInMB is {config.MemoryInMB} MB. Windows Sandbox requires at least 2048 MB and will automatically bump insufficient values to 2048 MB."));
        }
        else if (config.UseCustomMemory && hostTotalMemoryMb is > 0 && config.MemoryInMB > (long)(hostTotalMemoryMb.Value * 0.75))
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Warning,
                "Host RAM Guardrail",
                $"Requested MemoryInMB ({config.MemoryInMB:N0} MB) exceeds 75% of your host's total physical RAM ({hostTotalMemoryMb.Value:N0} MB). Consider lowering it to avoid host memory pressure."));
        }

        if (WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.Networking, config.Networking))
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Info,
                "Networking",
                "Networking is effectively enabled. Untrusted apps inside the sandbox can reach the internet and your local network."));
        }

        if (WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.ProtectedClient, config.ProtectedClient) &&
            WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.ClipboardRedirection, config.ClipboardRedirection))
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Info,
                "ProtectedClient",
                "Protected Client mode is enabled alongside Clipboard Redirection. Protected Client may restrict copying/pasting files in and out of the sandbox."));
        }

        for (var i = 0; i < config.MappedFolders.Count; i++)
        {
            var folder = config.MappedFolders[i];
            var label = $"MappedFolder #{i + 1}";

            if (string.IsNullOrWhiteSpace(folder.HostFolder))
            {
                diagnostics.Add(new ValidationDiagnostic(
                    DiagnosticSeverity.Error,
                    label,
                    "HostFolder is empty. Windows Sandbox requires an existing host directory path."));
            }
            else
            {
                var trimmed = folder.HostFolder.Trim();
                var expanded = Environment.ExpandEnvironmentVariables(trimmed);
                if (!Path.IsPathRooted(expanded))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        DiagnosticSeverity.Error,
                        label,
                        $"HostFolder '{trimmed}' appears to be a relative path. Relative paths are not supported by Windows Sandbox."));
                }
                else if (!Directory.Exists(expanded))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        DiagnosticSeverity.Warning,
                        label,
                        $"HostFolder '{trimmed}' does not currently exist on this host. Windows Sandbox will fail to start unless it exists."));
                }
            }

            if (!string.IsNullOrWhiteSpace(folder.SandboxFolder))
            {
                var trimmedSandbox = folder.SandboxFolder.Trim();
                if (!Path.IsPathRooted(trimmedSandbox))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        DiagnosticSeverity.Warning,
                        label,
                        $"SandboxFolder '{trimmedSandbox}' should be an absolute path inside the sandbox (e.g. C:\\Users\\WDAGUtilityAccount\\Desktop\\Shared)."));
                }
            }

            if (!folder.ReadOnly)
            {
                diagnostics.Add(new ValidationDiagnostic(
                    DiagnosticSeverity.Warning,
                    label,
                    $"HostFolder '{folder.HostFolder}' is mapped Read/Write (ReadOnly=false). Changes made in the sandbox will persist on your host."));
            }
        }

        if (localPolicies is not null)
        {
            CheckPolicyConflict(diagnostics, localPolicies, "AllowVGPU", "vGPU",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.VGpu, config.VGpu));
            CheckPolicyConflict(diagnostics, localPolicies, "AllowNetworking", "Networking",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.Networking, config.Networking));
            CheckPolicyConflict(diagnostics, localPolicies, "AllowAudioInput", "AudioInput",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.AudioInput, config.AudioInput));
            CheckPolicyConflict(diagnostics, localPolicies, "AllowVideoInput", "VideoInput",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.VideoInput, config.VideoInput));
            CheckPolicyConflict(diagnostics, localPolicies, "AllowPrinterRedirection", "PrinterRedirection",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.PrinterRedirection, config.PrinterRedirection));
            CheckPolicyConflict(diagnostics, localPolicies, "AllowClipboardRedirection", "ClipboardRedirection",
                WsbDocumentationCatalog.IsEffectivelyEnabled(WsbDocumentationCatalog.ClipboardRedirection, config.ClipboardRedirection));

            if (config.MappedFolders.Count > 0)
            {
                var mappedPolicy = localPolicies.FirstOrDefault(p => p.PolicyName == "AllowMappedFolders");
                if (mappedPolicy?.LiveState == PolicyState.Disabled)
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        DiagnosticSeverity.Warning,
                        "Local Policy Conflict",
                        "Local host policy AllowMappedFolders is set to Disabled (0). Mapped folders in this .wsb file will be blocked by the host policy."));
                }

                var writePolicy = localPolicies.FirstOrDefault(p => p.PolicyName == "AllowWriteToMappedFolders");
                if (writePolicy?.LiveState == PolicyState.Disabled && config.MappedFolders.Any(f => !f.ReadOnly))
                {
                    diagnostics.Add(new ValidationDiagnostic(
                        DiagnosticSeverity.Warning,
                        "Local Policy Conflict",
                        "Local host policy AllowWriteToMappedFolders is set to Disabled (0). Writable mapped folders will be forced read-only by host policy."));
                }
            }
        }

        var guestTweaks = new List<string>();
        if (config.DisableSmartAppControlInSandbox) guestTweaks.Add("Smart App Control Off");
        if (config.DisableSmartScreenInSandbox) guestTweaks.Add("SmartScreen Off");
        if (config.DisableDefenderInSandbox) guestTweaks.Add("Defender Real-Time Off");
        if (config.ExplorerPowerUserInSandbox) guestTweaks.Add("Explorer Extensions + Hidden Files");

        if (guestTweaks.Count > 0)
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Info,
                "Guest Startup Tweaks",
                $"Active inside Sandbox only (host PC unaffected): {string.Join(", ", guestTweaks)}."));
        }

        if (!string.IsNullOrWhiteSpace(config.AccountPassword))
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Warning,
                "AccountPassword",
                "AccountPassword is stored in plain text inside the .wsb XML file. Avoid committing or sharing files containing credentials."));
        }

        var advancedActive = GetActiveAdvancedSettings(config);
        if (advancedActive.Count > 0)
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Info,
                "Undocumented Settings",
                $"Using {advancedActive.Count} undocumented/experimental parameter(s): {string.Join(", ", advancedActive)}. Support depends on your Windows Sandbox build."));
        }

        return diagnostics;
    }

    public static WsbReadableSummary BuildReadableSummary(WsbConfiguration config)
    {
        var enabled = new List<string>();
        var disabled = new List<string>();

        void Classify(WsbSettingInfo info, WsbToggleValue val)
        {
            var isEffective = WsbDocumentationCatalog.IsEffectivelyEnabled(info, val);
            var suffix = val == WsbToggleValue.Default ? " (via Default)" : " (Explicit)";
            if (isEffective)
                enabled.Add($"{info.DisplayName}{suffix}");
            else
                disabled.Add($"{info.DisplayName}{suffix}");
        }

        Classify(WsbDocumentationCatalog.VGpu, config.VGpu);
        Classify(WsbDocumentationCatalog.Networking, config.Networking);
        Classify(WsbDocumentationCatalog.ProtectedClient, config.ProtectedClient);
        Classify(WsbDocumentationCatalog.ClipboardRedirection, config.ClipboardRedirection);
        Classify(WsbDocumentationCatalog.AudioInput, config.AudioInput);
        Classify(WsbDocumentationCatalog.VideoInput, config.VideoInput);
        Classify(WsbDocumentationCatalog.PrinterRedirection, config.PrinterRedirection);

        var memoryText = config.UseCustomMemory
            ? config.MemoryInMB < 2048
                ? $"{config.MemoryInMB} MB configured (Windows Sandbox will bump to 2048 MB minimum)"
                : $"{config.MemoryInMB} MB"
            : "Default (up to 4096 MB)";

        var roCount = config.MappedFolders.Count(f => f.ReadOnly);
        var rwCount = config.MappedFolders.Count(f => !f.ReadOnly);
        var foldersText = config.MappedFolders.Count == 0
            ? "None"
            : $"{config.MappedFolders.Count} folder(s) ({roCount} read-only, {rwCount} read/write)";

        var logonLines = new List<string>();
        if (config.DisableSmartAppControlInSandbox)
        {
            disabled.Add("Smart App Control inside Sandbox");
            logonLines.Add("Disable SAC");
        }
        if (config.DisableSmartScreenInSandbox)
        {
            disabled.Add("SmartScreen inside Sandbox");
            logonLines.Add("Disable SmartScreen");
        }
        if (config.DisableDefenderInSandbox)
        {
            disabled.Add("Defender Real-Time inside Sandbox");
            logonLines.Add("Disable Defender RT");
        }
        if (config.ExplorerPowerUserInSandbox)
        {
            enabled.Add("Explorer File Extensions & Hidden Files (Guest)");
            logonLines.Add("Explorer Power-User");
        }
        if (!string.IsNullOrWhiteSpace(config.LogonCommand))
        {
            logonLines.AddRange(
                config.LogonCommand.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(s => s.Trim())
                    .Where(s => !string.IsNullOrWhiteSpace(s)));
        }

        var logonText = logonLines.Count switch
        {
            0 => "None",
            1 => logonLines[0],
            _ => $"{logonLines.Count} commands ({logonLines[0]} + {logonLines.Count - 1} more)"
        };

        var advanced = GetActiveAdvancedSettings(config);
        var advancedText = advanced.Count > 0 ? string.Join("  •  ", advanced) : "None";

        return new WsbReadableSummary(
            EnabledItems: enabled.Count > 0 ? string.Join("  •  ", enabled) : "None",
            DisabledItems: disabled.Count > 0 ? string.Join("  •  ", disabled) : "None",
            MemorySummary: memoryText,
            MappedFoldersSummary: foldersText,
            LogonCommandSummary: logonText,
            AdvancedSummary: advancedText);
    }

    private static List<string> GetActiveAdvancedSettings(WsbConfiguration config)
    {
        var list = new List<string>();
        if (config.SmartCardRedirection != WsbToggleValue.Default) list.Add($"SmartCardRedirection={config.SmartCardRedirection}");
        if (config.FullScreenMode != WsbToggleValue.Default) list.Add($"FullScreenMode={config.FullScreenMode}");
        if (config.UseTargetDisplay) list.Add($"TargetDisplay={config.TargetDisplay}");
        if (config.RdpTransport != WsbRdpTransport.Default) list.Add($"RdpTransport={config.RdpTransport}");
        if (config.RailMode != WsbToggleValue.Default) list.Add($"RailMode={config.RailMode}");
        if (config.RebootSupport != WsbToggleValue.Default) list.Add($"RebootSupport={config.RebootSupport}");
        if (config.PersistenceSupport != WsbToggleValue.Default) list.Add($"PersistenceSupport={config.PersistenceSupport}");
        if (!string.IsNullOrWhiteSpace(config.AccountUser)) list.Add($"AccountUser={config.AccountUser.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.AccountPassword)) list.Add("AccountPassword=(set)");
        if (config.UseStorageConfiguration) list.Add($"StorageConfiguration({config.DiskSizeInMB} MB)");
        if (!string.IsNullOrWhiteSpace(config.DisplayName)) list.Add($"DisplayName={config.DisplayName.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.WorkingDirectory)) list.Add($"WorkingDirectory={config.WorkingDirectory.Trim()}");
        if (!string.IsNullOrWhiteSpace(config.SandboxName)) list.Add($"SandboxName={config.SandboxName.Trim()}");
        if (config.SandboxType != WsbSandboxType.Default) list.Add($"SandboxType={config.SandboxType}");
        if (config.SilentMode != WsbToggleValue.Default) list.Add($"SilentMode={config.SilentMode}");
        if (!string.IsNullOrWhiteSpace(config.ExitInfoPath)) list.Add($"ExitInfoPath={config.ExitInfoPath.Trim()}");
        return list;
    }

    private static string StripKnownStartupTweaks(string command, WsbConfiguration config)
    {
        var working = command.Trim();
        var hadPrefix = working.StartsWith("cmd.exe /c ", StringComparison.OrdinalIgnoreCase);
        if (hadPrefix)
        {
            working = working["cmd.exe /c ".Length..].Trim();
        }

        var matchedAny = false;
        (string Snippet, Action Apply)[] known =
        [
            (SmartAppControlSnippet, () => config.DisableSmartAppControlInSandbox = true),
            (SmartScreenSnippet, () => config.DisableSmartScreenInSandbox = true),
            (DefenderSnippet, () => config.DisableDefenderInSandbox = true),
            (ExplorerPowerUserSnippet, () => config.ExplorerPowerUserInSandbox = true)
        ];

        foreach (var (snippet, apply) in known)
        {
            var idx = working.IndexOf(snippet, StringComparison.OrdinalIgnoreCase);
            if (idx >= 0)
            {
                apply();
                matchedAny = true;
                working = working.Remove(idx, snippet.Length).Trim();
                while (working.StartsWith("&&")) working = working[2..].Trim();
                while (working.EndsWith("&&")) working = working[..^2].Trim();
                working = working.Replace("&&  &&", "&&").Replace("&& &&", "&&").Trim();
            }
        }

        if (!matchedAny)
            return command;

        return working;
    }

    private static void CheckPolicyConflict(
        List<ValidationDiagnostic> diagnostics,
        IReadOnlyCollection<SandboxPolicyItem> localPolicies,
        string policyName,
        string wsbSettingName,
        bool wsbRequestsEnabled)
    {
        if (!wsbRequestsEnabled) return;
        var policy = localPolicies.FirstOrDefault(p => p.PolicyName == policyName);
        if (policy?.LiveState == PolicyState.Disabled)
        {
            diagnostics.Add(new ValidationDiagnostic(
                DiagnosticSeverity.Warning,
                "Local Policy Conflict",
                $"Local host policy {policyName} is Disabled (0) in Registry, which overrides <{wsbSettingName}> in this .wsb file."));
        }
    }

    private static void AddToggleIfNeeded(XElement root, string elementName, WsbToggleValue value, bool includeDefault)
    {
        if (value == WsbToggleValue.Default && !includeDefault)
            return;

        root.Add(new XElement(elementName, value.ToString()));
    }

    private static XElement? FindChild(XElement parent, string name) =>
        parent.Elements().FirstOrDefault(e => string.Equals(e.Name.LocalName, name, StringComparison.OrdinalIgnoreCase));

    private static WsbToggleValue ParseToggle(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return WsbToggleValue.Default;

        return raw.Trim().ToLowerInvariant() switch
        {
            "enable" or "enabled" or "true" or "1" => WsbToggleValue.Enable,
            "disable" or "disabled" or "false" or "0" => WsbToggleValue.Disable,
            _ => WsbToggleValue.Default
        };
    }
}

public sealed record WsbReadableSummary(
    string EnabledItems,
    string DisabledItems,
    string MemorySummary,
    string MappedFoldersSummary,
    string LogonCommandSummary,
    string AdvancedSummary = "None");
