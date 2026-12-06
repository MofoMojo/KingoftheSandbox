using System.Diagnostics;
using System.IO;
using System.Security.Principal;
using System.Text;
using KingoftheSandbox.Models;
using Microsoft.Win32;

namespace KingoftheSandbox.Services;

public sealed record PolicyReadableSummary(
    string EnabledPolicies,
    string DisabledPolicies,
    string NotConfiguredPolicies,
    string EffectiveSummaryLine,
    int PendingChangeCount,
    string InternalOverridesSummary = "None");

public static class SandboxPolicyService
{
    public const string SandboxPolicySubKey = @"SOFTWARE\Policies\Microsoft\Windows\Sandbox";
    public const string FullSandboxPolicyKeyPath = @"HKEY_LOCAL_MACHINE\" + SandboxPolicySubKey;

    public const string InternalSandboxPolicySubKey = @"SOFTWARE\Microsoft\Windows Sandbox\Policy";
    public const string CmServicePolicySubKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Containers\CmService\Policy";

    private const string TerminalServicesPolicySubKey = @"SOFTWARE\Policies\Microsoft\Windows NT\Terminal Services";
    private const string DeviceGuardSubKey = @"SYSTEM\CurrentControlSet\Control\DeviceGuard";

    public static bool IsRunningAsAdministrator()
    {
        using var identity = WindowsIdentity.GetCurrent();
        var principal = new WindowsPrincipal(identity);
        return principal.IsInRole(WindowsBuiltInRole.Administrator);
    }

    public static List<SandboxPolicyItem> CreatePolicyCatalog() =>
    [
        new SandboxPolicyItem
        {
            PolicyName = "AllowVGPU",
            FriendlyName = "Allow vGPU sharing for Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowVGPU",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowVGPU",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Enables or disables hardware-accelerated virtualized GPU (vGPU) sharing in Windows Sandbox.",
            EnabledExplanation = "Enabled (1): vGPU is permitted in Windows Sandbox (hardware-accelerated graphics).",
            DisabledExplanation = "Disabled (0): vGPU is blocked. Windows Sandbox falls back to WARP software rendering, which may be slower.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (vGPU supported on non-Arm64 devices).",
            SecurityNote = "Enabling virtualized GPU can potentially increase the attack surface of the sandbox."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowNetworking",
            FriendlyName = "Allow networking in Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowNetworking",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowNetworking",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Enables or disables networking in Windows Sandbox. Disabling network access reduces the attack surface.",
            EnabledExplanation = "Enabled (1): Networking is permitted via a virtual switch on the host connected to the sandbox via a virtual NIC.",
            DisabledExplanation = "Disabled (0): Networking is completely disabled in Windows Sandbox (overrides .wsb <Networking>Enable</Networking>).",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (networking is allowed unless disabled in a .wsb file).",
            SecurityNote = "Enabling networking can expose untrusted applications inside the sandbox to your internal network."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowAudioInput",
            FriendlyName = "Allow audio input in Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowAudioInput",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowAudioInput",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Enables or disables host microphone / audio input sharing into Windows Sandbox.",
            EnabledExplanation = "Enabled (1): Windows Sandbox can receive microphone/audio input from the host.",
            DisabledExplanation = "Disabled (0): Windows Sandbox cannot receive audio input from the host. Apps using a microphone may not work.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (host microphone input is allowed).",
            SecurityNote = "There may be privacy and security implications of exposing host audio input to the container."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowVideoInput",
            FriendlyName = "Allow video input in Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowVideoInput",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowVideoInput",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = false,
            Summary = "Enables or disables host webcam / video input sharing into Windows Sandbox.",
            EnabledExplanation = "Enabled (1): Video/webcam input is permitted in Windows Sandbox.",
            DisabledExplanation = "Disabled (0): Video/webcam input is blocked in Windows Sandbox. Apps requiring a webcam may not function.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Disabled (video input is not shared unless enabled).",
            SecurityNote = "There may be privacy and security implications of exposing host video input to the container."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowPrinterRedirection",
            FriendlyName = "Allow printer sharing with Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowPrinterRedirection",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowPrinterRedirection",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = false,
            Summary = "Enables or disables sharing of host printers into Windows Sandbox.",
            EnabledExplanation = "Enabled (1): Host printers are permitted to be shared into Windows Sandbox.",
            DisabledExplanation = "Disabled (0): Windows Sandbox cannot view or print to printers from the host.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Disabled (printer redirection is off)."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowClipboardRedirection",
            FriendlyName = "Allow clipboard sharing with Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowClipboardRedirection",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowClipboardRedirection",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 10 2004+ and Windows 11 21H2+",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Enables or disables clipboard sharing (copy/paste of text and files) between the host and Windows Sandbox.",
            EnabledExplanation = "Enabled (1): Copy and paste between the host and Windows Sandbox is permitted.",
            DisabledExplanation = "Disabled (0): Copy and paste in and out of Windows Sandbox is restricted.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (clipboard sharing is permitted)."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowMappedFolders",
            FriendlyName = "Allow mapping folders into Windows Sandbox",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowMappedFolders",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowMappedFolders",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 11, version 24H2 [10.0.26100] and later",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Enables or disables mapping host folders into Windows Sandbox.",
            EnabledExplanation = "Enabled (1): Mapping folders from the host into Windows Sandbox is permitted (write access controlled by AllowWriteToMappedFolders).",
            DisabledExplanation = "Disabled (0): Mapping folders from the host into Windows Sandbox is completely blocked.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (mapped folders are permitted).",
            SecurityNote = "Exposing host directories into the container may allow malicious software to steal data or modify host files."
        },
        new SandboxPolicyItem
        {
            PolicyName = "AllowWriteToMappedFolders",
            FriendlyName = "Allow Sandbox to write to mapped folders",
            RegistryKeyPath = FullSandboxPolicyKeyPath,
            RegistryValueName = "AllowWriteToMappedFolders",
            OmaUri = "./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowWriteToMappedFolders",
            GroupPolicyPath = @"Computer Configuration > Administrative Templates > Windows Components > Windows Sandbox (Checkbox under Allow mapping folders)",
            AdmxFileName = "WindowsSandbox.admx",
            ApplicableOs = "Windows 11, version 24H2 [10.0.26100] and later",
            SupportedEditions = "Pro, Enterprise, Education, IoT Enterprise / LTSC",
            DefaultWhenNotConfiguredIsEnabled = true,
            Summary = "Controls whether Windows Sandbox can write to mapped host folders, or is restricted to read-only access.",
            EnabledExplanation = "Enabled (1): Windows Sandbox is permitted to write to mapped folders (when AllowMappedFolders is Enabled and .wsb sets ReadOnly=false).",
            DisabledExplanation = "Disabled (0): Mapped folders are forced read-only; Windows Sandbox can read files but cannot modify or create files on the host.",
            NotConfiguredExplanation = "Not Configured (value absent): Defaults to Enabled (write access follows the .wsb ReadOnly setting).",
            SecurityNote = "Disabling write access prevents sandboxed apps from altering or encrypting mapped host folders.",
            DependsOnPolicyName = "AllowMappedFolders",
            DependencyNote = "Depends on AllowMappedFolders = 1 (Enabled). If AllowMappedFolders is Disabled (0), folder mapping is blocked entirely."
        }
    ];

    public static List<InternalRegistrySetting> CreateInternalRegistryCatalog() =>
    [
        new InternalRegistrySetting
        {
            Id = "DisableStoreApp",
            FriendlyName = "Disable Store / MSIX Windows Sandbox App",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "DisableStoreApp",
            ValueKind = InternalRegValueKind.DWordToggle,
            Summary = "Controls whether WindowsSandbox.exe redirects to the Microsoft Store / MSIX preview Windows Sandbox app or stays on the classic inbox client.",
            EnabledOrSetExplanation = "Enabled (1): Disables the Store/MSIX Windows Sandbox app redirection and forces the classic inbox WindowsSandbox client.",
            DisabledOrEmptyExplanation = "Disabled (0) or Not Configured: Allows WindowsSandbox.exe to launch the Store/MSIX Windows Sandbox app when installed."
        },
        new InternalRegistrySetting
        {
            Id = "InstallStoreAppInBackground",
            FriendlyName = "Install Store Windows Sandbox App in Background",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "InstallStoreAppInBackground",
            ValueKind = InternalRegValueKind.DWordToggle,
            Summary = "Controls whether WindowsSandbox.exe attempts to install the Store-delivered Windows Sandbox app in the background.",
            EnabledOrSetExplanation = "Enabled (1): Permits background installation of the Store Windows Sandbox package.",
            DisabledOrEmptyExplanation = "Disabled (0): Suppresses background installation of the Store app. Not Configured uses Windows default behavior."
        },
        new InternalRegistrySetting
        {
            Id = "DebugTracePolicy",
            FriendlyName = "Enable Diagnostic WPR Tracing (DebugTracePolicy)",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "DebugTracePolicy",
            ValueKind = InternalRegValueKind.DWordToggle,
            Summary = "Enables Windows Performance Recorder (WPR) diagnostic ETW tracing during Windows Sandbox startup and execution.",
            EnabledOrSetExplanation = "Enabled (1): Activates automatic WPR diagnostic trace capture using the configured .wprp profile and output directory.",
            DisabledOrEmptyExplanation = "Disabled (0) or Not Configured: Diagnostic WPR tracing is off."
        },
        new InternalRegistrySetting
        {
            Id = "DebugTraceWprpPath",
            FriendlyName = "WPR Profile File Path (DebugTraceWprpPath)",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "DebugTraceWprpPath",
            ValueKind = InternalRegValueKind.StringValue,
            Summary = "Full path to a Windows Performance Recorder Profile (.wprp) XML file defining which ETW providers and kernel events to capture.",
            EnabledOrSetExplanation = "Set string: Full path to a .wprp file (e.g. C:\\SandboxDebug\\Wprp\\SandboxTrace.wprp).",
            DisabledOrEmptyExplanation = "Empty / Not Configured: Uses built-in default path (C:\\SandboxDebug\\Wprp\\SandboxTrace.wprp) when tracing is enabled.",
            DefaultHint = @"e.g. C:\SandboxDebug\Wprp\SandboxTrace.wprp"
        },
        new InternalRegistrySetting
        {
            Id = "DebugTraceWprpProfile",
            FriendlyName = "WPR Profile Name (DebugTraceWprpProfile)",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "DebugTraceWprpProfile",
            ValueKind = InternalRegValueKind.StringValue,
            Summary = "Name of the specific <Profile> element inside the .wprp XML file to record (e.g. 'SandboxTrace.Verbose.File').",
            EnabledOrSetExplanation = "Set string: Exact profile name defined inside your .wprp XML file.",
            DisabledOrEmptyExplanation = "Empty / Not Configured: Uses default profile name.",
            DefaultHint = "e.g. SandboxTrace.Verbose.File"
        },
        new InternalRegistrySetting
        {
            Id = "DebugTraceOutputDir",
            FriendlyName = "WPR Trace Output Directory (DebugTraceOutputDir)",
            RegistrySubKey = InternalSandboxPolicySubKey,
            RegistryValueName = "DebugTraceOutputDir",
            ValueKind = InternalRegValueKind.StringValue,
            Summary = "Folder where Windows Sandbox writes captured .etl diagnostic trace files when DebugTracePolicy is enabled.",
            EnabledOrSetExplanation = "Set string: Existing local directory path for .etl output.",
            DisabledOrEmptyExplanation = "Empty / Not Configured: Uses default folder (C:\\SandboxDebug\\Traces).",
            DefaultHint = @"e.g. C:\SandboxDebug\Traces"
        },
        new InternalRegistrySetting
        {
            Id = "DevelopmentMode",
            FriendlyName = "Container Manager Service Development Mode",
            RegistrySubKey = CmServicePolicySubKey,
            RegistryValueName = "DevelopmentMode",
            ValueKind = InternalRegValueKind.DWordToggle,
            Summary = "Internal Container Manager Service (CmService) flag checked by WindowsSandbox.exe to unlock development/diagnostic behaviors.",
            EnabledOrSetExplanation = "Enabled (1): Enables CmService DevelopmentMode (used internally for debugging/testing container features).",
            DisabledOrEmptyExplanation = "Disabled (0) or Not Configured: Standard production mode."
        }
    ];

    public static void RefreshInternalFromRegistry(IEnumerable<InternalRegistrySetting> settings, bool syncDesiredToLive = true)
    {
        foreach (var group in settings.GroupBy(s => s.RegistrySubKey, StringComparer.OrdinalIgnoreCase))
        {
            using var key = Registry.LocalMachine.OpenSubKey(group.Key, writable: false);
            foreach (var item in group)
            {
                var raw = key?.GetValue(item.RegistryValueName);
                if (item.IsDWordToggle)
                {
                    item.LiveDWordState = raw is int intVal
                        ? intVal switch { 1 => PolicyState.Enabled, 0 => PolicyState.Disabled, _ => PolicyState.NotConfigured }
                        : PolicyState.NotConfigured;

                    if (syncDesiredToLive)
                        item.DesiredDWordState = item.LiveDWordState;
                }
                else
                {
                    if (raw is string strVal)
                    {
                        item.LiveStringExists = true;
                        item.LiveStringValue = strVal;
                    }
                    else
                    {
                        item.LiveStringExists = false;
                        item.LiveStringValue = string.Empty;
                    }

                    if (syncDesiredToLive)
                        item.DesiredStringValue = item.LiveStringExists ? item.LiveStringValue : string.Empty;
                }
            }
        }
    }

    public static void ApplyInternalToRegistry(IEnumerable<InternalRegistrySetting> settings)
    {
        var all = settings.ToList();
        foreach (var group in all.GroupBy(s => s.RegistrySubKey, StringComparer.OrdinalIgnoreCase))
        {
            var items = group.ToList();
            var anyToWrite = items.Any(i =>
                i.IsDWordToggle
                    ? i.DesiredDWordState != PolicyState.NotConfigured
                    : !string.IsNullOrWhiteSpace(i.DesiredStringValue));

            using var key = anyToWrite
                ? Registry.LocalMachine.CreateSubKey(group.Key, writable: true)
                : Registry.LocalMachine.OpenSubKey(group.Key, writable: true);

            if (key is null) continue;

            foreach (var item in items)
            {
                if (item.IsDWordToggle)
                {
                    switch (item.DesiredDWordState)
                    {
                        case PolicyState.Enabled:
                            key.SetValue(item.RegistryValueName, 1, RegistryValueKind.DWord);
                            break;
                        case PolicyState.Disabled:
                            key.SetValue(item.RegistryValueName, 0, RegistryValueKind.DWord);
                            break;
                        case PolicyState.NotConfigured:
                            if (key.GetValue(item.RegistryValueName) is not null)
                                key.DeleteValue(item.RegistryValueName, throwOnMissingValue: false);
                            break;
                    }
                }
                else
                {
                    var trimmed = item.DesiredStringValue?.Trim() ?? string.Empty;
                    if (!string.IsNullOrEmpty(trimmed))
                    {
                        key.SetValue(item.RegistryValueName, trimmed, RegistryValueKind.String);
                    }
                    else if (key.GetValue(item.RegistryValueName) is not null)
                    {
                        key.DeleteValue(item.RegistryValueName, throwOnMissingValue: false);
                    }
                }
            }
        }

        RefreshInternalFromRegistry(all, syncDesiredToLive: true);
    }

    public static void RefreshFromRegistry(IEnumerable<SandboxPolicyItem> policies, bool syncDesiredToLive = true)
    {
        using var key = Registry.LocalMachine.OpenSubKey(SandboxPolicySubKey, writable: false);

        foreach (var policy in policies)
        {
            var raw = key?.GetValue(policy.RegistryValueName);
            if (raw is int intVal)
            {
                policy.LiveRawValue = intVal;
                policy.LiveState = intVal switch
                {
                    1 => PolicyState.Enabled,
                    0 => PolicyState.Disabled,
                    _ => PolicyState.NotConfigured
                };
            }
            else
            {
                policy.LiveRawValue = null;
                policy.LiveState = PolicyState.NotConfigured;
            }

            if (syncDesiredToLive)
            {
                policy.DesiredState = policy.LiveState;
            }
        }

        UpdateDependencyWarnings(policies);
    }

    public static void UpdateDependencyWarnings(IEnumerable<SandboxPolicyItem> policies)
    {
        var list = policies.ToList();
        var lookup = list.ToDictionary(p => p.PolicyName, StringComparer.OrdinalIgnoreCase);

        foreach (var policy in list)
        {
            if (policy.DependsOnPolicyName is not null &&
                lookup.TryGetValue(policy.DependsOnPolicyName, out var parent))
            {
                policy.DependencyWarningActive =
                    policy.DesiredState != PolicyState.NotConfigured &&
                    parent.DesiredState == PolicyState.Disabled;
            }
            else
            {
                policy.DependencyWarningActive = false;
            }
        }
    }

    public static void ApplyToRegistry(IEnumerable<SandboxPolicyItem> policies)
    {
        var list = policies.ToList();
        var anyConfigured = list.Any(p => p.DesiredState != PolicyState.NotConfigured);

        using var key = anyConfigured
            ? Registry.LocalMachine.CreateSubKey(SandboxPolicySubKey, writable: true)
            : Registry.LocalMachine.OpenSubKey(SandboxPolicySubKey, writable: true);

        if (key is null)
        {
            // Key doesn't exist and everything is NotConfigured — nothing to write.
            RefreshFromRegistry(list, syncDesiredToLive: true);
            return;
        }

        foreach (var policy in list)
        {
            switch (policy.DesiredState)
            {
                case PolicyState.Enabled:
                    key.SetValue(policy.RegistryValueName, 1, RegistryValueKind.DWord);
                    break;
                case PolicyState.Disabled:
                    key.SetValue(policy.RegistryValueName, 0, RegistryValueKind.DWord);
                    break;
                case PolicyState.NotConfigured:
                    if (key.GetValue(policy.RegistryValueName) is not null)
                    {
                        key.DeleteValue(policy.RegistryValueName, throwOnMissingValue: false);
                    }
                    break;
            }
        }

        RefreshFromRegistry(list, syncDesiredToLive: true);
    }

    public static string GenerateRegFileContent(
        IEnumerable<SandboxPolicyItem> policies,
        IEnumerable<InternalRegistrySetting>? internalSettings = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("Windows Registry Editor Version 5.00");
        sb.AppendLine();
        sb.AppendLine("; Generated by KingoftheSandbox");
        sb.AppendLine("; Official WindowsSandbox Policy CSP / WindowsSandbox.admx Registry Settings");
        sb.AppendLine("; Restart Windows Sandbox for changes to take effect.");
        sb.AppendLine();
        sb.AppendLine($"[{FullSandboxPolicyKeyPath}]");

        foreach (var policy in policies)
        {
            var line = policy.DesiredState switch
            {
                PolicyState.Enabled => $"\"{policy.RegistryValueName}\"=dword:00000001",
                PolicyState.Disabled => $"\"{policy.RegistryValueName}\"=dword:00000000",
                _ => $"\"{policy.RegistryValueName}\"=-"
            };
            sb.AppendLine(line);
        }

        if (internalSettings is not null)
        {
            foreach (var group in internalSettings.GroupBy(s => s.FullRegistryKeyPath, StringComparer.OrdinalIgnoreCase))
            {
                var configured = group.Where(s =>
                    s.IsDWordToggle
                        ? s.DesiredDWordState != PolicyState.NotConfigured || s.LiveDWordState != PolicyState.NotConfigured
                        : !string.IsNullOrWhiteSpace(s.DesiredStringValue) || s.LiveStringExists).ToList();

                if (configured.Count == 0) continue;

                sb.AppendLine();
                sb.AppendLine("; Internal / Undocumented Windows Sandbox Registry Settings");
                sb.AppendLine($"[{group.Key}]");
                foreach (var item in configured)
                {
                    if (item.IsDWordToggle)
                    {
                        var line = item.DesiredDWordState switch
                        {
                            PolicyState.Enabled => $"\"{item.RegistryValueName}\"=dword:00000001",
                            PolicyState.Disabled => $"\"{item.RegistryValueName}\"=dword:00000000",
                            _ => $"\"{item.RegistryValueName}\"=-"
                        };
                        sb.AppendLine(line);
                    }
                    else
                    {
                        var trimmed = item.DesiredStringValue?.Trim() ?? string.Empty;
                        if (string.IsNullOrEmpty(trimmed))
                        {
                            sb.AppendLine($"\"{item.RegistryValueName}\"=-");
                        }
                        else
                        {
                            var escaped = trimmed.Replace("\\", "\\\\").Replace("\"", "\\\"");
                            sb.AppendLine($"\"{item.RegistryValueName}\"=\"{escaped}\"");
                        }
                    }
                }
            }
        }

        return sb.ToString();
    }

    public static List<RelatedHostDiagnostic> ReadRelatedHostDiagnostics()
    {
        var results = new List<RelatedHostDiagnostic>();

        // 1. Check if Windows Sandbox executable is present
        var sandboxExe = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), "WindowsSandbox.exe");
        var sandboxPresent = File.Exists(sandboxExe);
        results.Add(new RelatedHostDiagnostic(
            Name: "Windows Sandbox Optional Feature",
            SourcePath: sandboxExe,
            CurrentValue: sandboxPresent ? "Installed (WindowsSandbox.exe found)" : "Not detected in System32",
            Impact: sandboxPresent
                ? "Windows Sandbox feature is available on this machine."
                : "Enable 'Windows Sandbox' in Turn Windows features on or off (Pro/Enterprise/Education required).",
            IsRestrictiveOrMissing: !sandboxPresent));

        // 2. RDP Terminal Services policies that can affect Sandbox RDP session
        using (var tsKey = Registry.LocalMachine.OpenSubKey(TerminalServicesPolicySubKey, writable: false))
        {
            results.Add(BuildRdpDiagnostic(
                tsKey,
                "fDisableClip",
                "RDP Policy: Do not allow Clipboard redirection",
                "If set to 1, host RDP policy blocks clipboard redirection globally, which can affect Sandbox sessions."));

            results.Add(BuildRdpDiagnostic(
                tsKey,
                "fDisableCpm",
                "RDP Policy: Do not allow client printer redirection",
                "If set to 1, host RDP policy blocks printer redirection globally."));

            results.Add(BuildRdpDiagnostic(
                tsKey,
                "fDisableAudioCapture",
                "RDP Policy: Allow audio recording redirection",
                "If set to 1, host RDP policy disables microphone/audio capture redirection."));
        }

        // 3. Virtualization-Based Security (Device Guard)
        using (var dgKey = Registry.LocalMachine.OpenSubKey(DeviceGuardSubKey, writable: false))
        {
            var vbsVal = dgKey?.GetValue("EnableVirtualizationBasedSecurity");
            var vbsText = vbsVal is int v ? v switch
            {
                1 => "1 (Enabled)",
                0 => "0 (Disabled)",
                _ => $"{v}"
            } : "Not Configured (Absent)";

            results.Add(new RelatedHostDiagnostic(
                Name: "Virtualization-Based Security (VBS)",
                SourcePath: @"HKLM\" + DeviceGuardSubKey + @"\EnableVirtualizationBasedSecurity",
                CurrentValue: vbsText,
                Impact: "Informational: Windows Sandbox uses the Microsoft hypervisor for kernel isolation.",
                IsRestrictiveOrMissing: false));
        }

        return results;
    }

    public static PolicyReadableSummary BuildReadableSummary(
        IEnumerable<SandboxPolicyItem> policies,
        IEnumerable<InternalRegistrySetting>? internalSettings = null)
    {
        var list = policies.ToList();

        var enabled = new List<string>();
        var disabled = new List<string>();
        var notConfigured = new List<string>();
        var effectivelyAllowed = new List<string>();
        var effectivelyBlocked = new List<string>();

        foreach (var p in list)
        {
            switch (p.LiveState)
            {
                case PolicyState.Enabled:
                    enabled.Add(p.PolicyName);
                    break;
                case PolicyState.Disabled:
                    disabled.Add(p.PolicyName);
                    break;
                default:
                    var defText = p.DefaultWhenNotConfiguredIsEnabled ? "default: Allowed" : "default: Blocked";
                    notConfigured.Add($"{p.PolicyName} ({defText})");
                    break;
            }

            if (p.EffectiveLiveIsEnabled)
                effectivelyAllowed.Add(p.PolicyName);
            else
                effectivelyBlocked.Add(p.PolicyName);
        }

        var internalList = internalSettings?.ToList() ?? [];
        var internalActive = new List<string>();
        foreach (var item in internalList)
        {
            if (item.IsDWordToggle && item.LiveDWordState != PolicyState.NotConfigured)
            {
                internalActive.Add($"{item.RegistryValueName}={(item.LiveDWordState == PolicyState.Enabled ? 1 : 0)}");
            }
            else if (item.IsStringValue && item.LiveStringExists)
            {
                internalActive.Add($"{item.RegistryValueName}=\"{item.LiveStringValue}\"");
            }
        }

        var pending = list.Count(p => p.HasPendingChange) + internalList.Count(i => i.HasPendingChange);
        var effectiveLine = $"Effective right now on this PC: {effectivelyAllowed.Count} Allowed ({(effectivelyAllowed.Count > 0 ? string.Join(", ", effectivelyAllowed) : "None")})  |  {effectivelyBlocked.Count} Blocked ({(effectivelyBlocked.Count > 0 ? string.Join(", ", effectivelyBlocked) : "None")})";

        return new PolicyReadableSummary(
            EnabledPolicies: enabled.Count > 0 ? string.Join("  •  ", enabled) : "None explicitly set to 1",
            DisabledPolicies: disabled.Count > 0 ? string.Join("  •  ", disabled) : "None explicitly set to 0",
            NotConfiguredPolicies: notConfigured.Count > 0 ? string.Join("  •  ", notConfigured) : "None (all policies explicitly configured)",
            EffectiveSummaryLine: effectiveLine,
            PendingChangeCount: pending,
            InternalOverridesSummary: internalActive.Count > 0 ? string.Join("  •  ", internalActive) : "None configured");
    }

    public static bool TryRestartElevated()
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
            return false;

        try
        {
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                Verb = "runas"
            });
            return true;
        }
        catch
        {
            // User declined UAC prompt
            return false;
        }
    }

    private static RelatedHostDiagnostic BuildRdpDiagnostic(
        RegistryKey? tsKey,
        string valueName,
        string displayName,
        string impact)
    {
        var val = tsKey?.GetValue(valueName);
        var isBlocked = val is int i && i == 1;
        var text = val is int n
            ? n == 1 ? "1 (Blocked by RDP policy)" : $"{n} (Allowed)"
            : "Not Configured (Absent)";

        return new RelatedHostDiagnostic(
            Name: displayName,
            SourcePath: @"HKLM\" + TerminalServicesPolicySubKey + @"\" + valueName,
            CurrentValue: text,
            Impact: impact,
            IsRestrictiveOrMissing: isBlocked);
    }
}
