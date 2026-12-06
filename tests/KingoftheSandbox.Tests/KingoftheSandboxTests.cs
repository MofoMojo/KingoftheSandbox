using System.IO;
using KingoftheSandbox.Models;
using KingoftheSandbox.Services;

namespace KingoftheSandbox.Tests;

public class KingoftheSandboxTests
{
    [Fact]
    public void WsbSerializer_RoundTrips_AllSupportedSettings()
    {
        var original = new WsbConfiguration
        {
            VGpu = WsbToggleValue.Disable,
            Networking = WsbToggleValue.Disable,
            AudioInput = WsbToggleValue.Enable,
            VideoInput = WsbToggleValue.Enable,
            ProtectedClient = WsbToggleValue.Enable,
            PrinterRedirection = WsbToggleValue.Enable,
            ClipboardRedirection = WsbToggleValue.Disable,
            UseCustomMemory = true,
            MemoryInMB = 8192,
            LogonCommand = @"explorer.exe C:\Users\WDAGUtilityAccount\Desktop\Shared"
        };
        original.MappedFolders.Add(new MappedFolderEntry
        {
            HostFolder = @"C:\SharedReadOnly",
            SandboxFolder = @"C:\Users\WDAGUtilityAccount\Desktop\Shared",
            ReadOnly = true
        });
        original.MappedFolders.Add(new MappedFolderEntry
        {
            HostFolder = @"C:\SharedWritable",
            SandboxFolder = "",
            ReadOnly = false
        });

        var xml = WsbSerializer.Serialize(original);
        var parsed = WsbSerializer.Deserialize(xml);

        Assert.Equal(WsbToggleValue.Disable, parsed.VGpu);
        Assert.Equal(WsbToggleValue.Disable, parsed.Networking);
        Assert.Equal(WsbToggleValue.Enable, parsed.AudioInput);
        Assert.Equal(WsbToggleValue.Enable, parsed.VideoInput);
        Assert.Equal(WsbToggleValue.Enable, parsed.ProtectedClient);
        Assert.Equal(WsbToggleValue.Enable, parsed.PrinterRedirection);
        Assert.Equal(WsbToggleValue.Disable, parsed.ClipboardRedirection);
        Assert.True(parsed.UseCustomMemory);
        Assert.Equal(8192, parsed.MemoryInMB);
        Assert.Equal(original.LogonCommand, parsed.LogonCommand);

        Assert.Equal(2, parsed.MappedFolders.Count);
        Assert.Equal(@"C:\SharedReadOnly", parsed.MappedFolders[0].HostFolder);
        Assert.Equal(@"C:\Users\WDAGUtilityAccount\Desktop\Shared", parsed.MappedFolders[0].SandboxFolder);
        Assert.True(parsed.MappedFolders[0].ReadOnly);

        Assert.Equal(@"C:\SharedWritable", parsed.MappedFolders[1].HostFolder);
        Assert.Equal(string.Empty, parsed.MappedFolders[1].SandboxFolder);
        Assert.False(parsed.MappedFolders[1].ReadOnly);
    }

    [Fact]
    public void WsbSerializer_OmitsDefaultElements_UnlessExplicitlyRequested()
    {
        var config = new WsbConfiguration();

        var compactXml = WsbSerializer.Serialize(config, includeDefaultElements: false);
        Assert.DoesNotContain("<vGPU>", compactXml);
        Assert.DoesNotContain("<Networking>", compactXml);

        var fullXml = WsbSerializer.Serialize(config, includeDefaultElements: true);
        Assert.Contains("<vGPU>Default</vGPU>", fullXml);
        Assert.Contains("<Networking>Default</Networking>", fullXml);
        Assert.Contains("<ProtectedClient>Default</ProtectedClient>", fullXml);
    }

    [Fact]
    public void WsbSerializer_Validate_FlagsLowMemoryRelativeFolderAndPolicyConflicts()
    {
        var config = new WsbConfiguration
        {
            Networking = WsbToggleValue.Enable,
            UseCustomMemory = true,
            MemoryInMB = 1024
        };
        config.MappedFolders.Add(new MappedFolderEntry
        {
            HostFolder = @"relative\folder",
            ReadOnly = false
        });

        var policies = SandboxPolicyService.CreatePolicyCatalog();
        policies.Single(p => p.PolicyName == "AllowNetworking").LiveState = PolicyState.Disabled;
        policies.Single(p => p.PolicyName == "AllowMappedFolders").LiveState = PolicyState.Disabled;

        var diagnostics = WsbSerializer.Validate(config, policies);

        Assert.Contains(diagnostics, d => d.Setting == "MemoryInMB" && d.Severity == DiagnosticSeverity.Warning);
        Assert.Contains(diagnostics, d => d.Severity == DiagnosticSeverity.Error && d.Message.Contains("relative path"));
        Assert.Contains(diagnostics, d => d.Setting == "Local Policy Conflict" && d.Message.Contains("AllowNetworking"));
        Assert.Contains(diagnostics, d => d.Setting == "Local Policy Conflict" && d.Message.Contains("AllowMappedFolders"));
    }

    [Fact]
    public void WsbSerializer_BuildReadableSummary_ReflectsEffectiveDefaults()
    {
        var config = new WsbConfiguration();
        var summary = WsbSerializer.BuildReadableSummary(config);

        Assert.Contains("Virtualized GPU (vGPU) (via Default)", summary.EnabledItems);
        Assert.Contains("Networking (via Default)", summary.EnabledItems);
        Assert.Contains("Clipboard Redirection (via Default)", summary.EnabledItems);
        Assert.Contains("Protected Client Mode (via Default)", summary.DisabledItems);
        Assert.Contains("Video Input (Webcam) (via Default)", summary.DisabledItems);
        Assert.Contains("Printer Redirection (via Default)", summary.DisabledItems);
        Assert.Equal("Default (up to 4096 MB)", summary.MemorySummary);
    }

    [Fact]
    public void SandboxPolicyService_CatalogHasAll8OfficialPolicies_AndGeneratesValidRegFile()
    {
        var policies = SandboxPolicyService.CreatePolicyCatalog();
        Assert.Equal(8, policies.Count);

        var expectedNames = new[]
        {
            "AllowVGPU",
            "AllowNetworking",
            "AllowAudioInput",
            "AllowVideoInput",
            "AllowPrinterRedirection",
            "AllowClipboardRedirection",
            "AllowMappedFolders",
            "AllowWriteToMappedFolders"
        };

        foreach (var name in expectedNames)
        {
            Assert.Contains(policies, p => p.RegistryValueName == name);
        }

        policies.Single(p => p.PolicyName == "AllowNetworking").DesiredState = PolicyState.Disabled;
        policies.Single(p => p.PolicyName == "AllowVGPU").DesiredState = PolicyState.Enabled;
        policies.Single(p => p.PolicyName == "AllowMappedFolders").DesiredState = PolicyState.Disabled;
        policies.Single(p => p.PolicyName == "AllowWriteToMappedFolders").DesiredState = PolicyState.Enabled;

        SandboxPolicyService.UpdateDependencyWarnings(policies);
        Assert.True(policies.Single(p => p.PolicyName == "AllowWriteToMappedFolders").DependencyWarningActive);

        var reg = SandboxPolicyService.GenerateRegFileContent(policies);
        Assert.Contains("Windows Registry Editor Version 5.00", reg);
        Assert.Contains(@"[HKEY_LOCAL_MACHINE\SOFTWARE\Policies\Microsoft\Windows\Sandbox]", reg);
        Assert.Contains("\"AllowNetworking\"=dword:00000000", reg);
        Assert.Contains("\"AllowVGPU\"=dword:00000001", reg);
        Assert.Contains("\"AllowAudioInput\"=-", reg);
    }

    [Fact]
    public void SandboxPolicyService_BuildReadableSummary_SummarizesLiveStates()
    {
        var policies = SandboxPolicyService.CreatePolicyCatalog();
        policies.Single(p => p.PolicyName == "AllowNetworking").LiveState = PolicyState.Disabled;
        policies.Single(p => p.PolicyName == "AllowVideoInput").LiveState = PolicyState.Enabled;

        var summary = SandboxPolicyService.BuildReadableSummary(policies);

        Assert.Contains("AllowVideoInput", summary.EnabledPolicies);
        Assert.Contains("AllowNetworking", summary.DisabledPolicies);
        Assert.Contains("AllowVGPU (default: Allowed)", summary.NotConfiguredPolicies);
        Assert.Contains("AllowPrinterRedirection (default: Blocked)", summary.NotConfiguredPolicies);
    }

    [Fact]
    public void SandboxLauncherService_BuildsDirectWindowsSandboxExeStartInfo_WhenPresent()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"KotsTest_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var fakeExe = Path.Combine(tempDir, "WindowsSandbox.exe");
            File.WriteAllText(fakeExe, string.Empty);

            var startInfo = SandboxLauncherService.BuildLaunchStartInfo(@"C:\Configs\My Sandbox.wsb", tempDir);

            Assert.Equal(fakeExe, startInfo.FileName);
            Assert.Equal("\"C:\\Configs\\My Sandbox.wsb\"", startInfo.Arguments);
            Assert.False(startInfo.UseShellExecute);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SandboxLauncherService_FallsBackToShellExecute_WhenExecutableNotFound()
    {
        var missingDir = Path.Combine(Path.GetTempPath(), $"KotsMissing_{Guid.NewGuid():N}");

        var startInfo = SandboxLauncherService.BuildLaunchStartInfo(@"C:\Configs\Test.wsb", missingDir);

        Assert.Equal(@"C:\Configs\Test.wsb", startInfo.FileName);
        Assert.True(startInfo.UseShellExecute);
    }

    [Fact]
    public void WsbSerializer_RoundTrips_AdvancedUndocumentedSettingsAndMultiLogonCommands()
    {
        var original = new WsbConfiguration
        {
            LogonCommand = "cmd.exe /c echo one\ncmd.exe /c echo two",
            SmartCardRedirection = WsbToggleValue.Enable,
            FullScreenMode = WsbToggleValue.Enable,
            UseTargetDisplay = true,
            TargetDisplay = 2,
            RdpTransport = WsbRdpTransport.TCP,
            RailMode = WsbToggleValue.Enable,
            RebootSupport = WsbToggleValue.Enable,
            PersistenceSupport = WsbToggleValue.Enable,
            AccountUser = "SandboxAdmin",
            AccountPassword = "TestPassword!",
            UseStorageConfiguration = true,
            StoragePath = @"D:\SandboxStore",
            DiskSizeInMB = 65536,
            DiskEncryption = WsbToggleValue.Enable,
            DisplayName = "Dev Profile",
            WorkingDirectory = @"C:\Work",
            SandboxName = "DevBox",
            SandboxType = WsbSandboxType.HyperV,
            SilentMode = WsbToggleValue.Disable,
            ExitInfoPath = @"C:\Temp\exit.json"
        };

        var xml = WsbSerializer.Serialize(original);
        var parsed = WsbSerializer.Deserialize(xml);

        Assert.Contains("<Command>cmd.exe /c echo one</Command>", xml);
        Assert.Contains("<Command>cmd.exe /c echo two</Command>", xml);
        Assert.Equal(WsbToggleValue.Enable, parsed.SmartCardRedirection);
        Assert.Equal(WsbToggleValue.Enable, parsed.FullScreenMode);
        Assert.True(parsed.UseTargetDisplay);
        Assert.Equal(2, parsed.TargetDisplay);
        Assert.Equal(WsbRdpTransport.TCP, parsed.RdpTransport);
        Assert.Equal(WsbToggleValue.Enable, parsed.RailMode);
        Assert.Equal(WsbToggleValue.Enable, parsed.RebootSupport);
        Assert.Equal(WsbToggleValue.Enable, parsed.PersistenceSupport);
        Assert.Equal("SandboxAdmin", parsed.AccountUser);
        Assert.Equal("TestPassword!", parsed.AccountPassword);
        Assert.True(parsed.UseStorageConfiguration);
        Assert.Equal(@"D:\SandboxStore", parsed.StoragePath);
        Assert.Equal(65536, parsed.DiskSizeInMB);
        Assert.Equal(WsbToggleValue.Enable, parsed.DiskEncryption);
        Assert.Equal("Dev Profile", parsed.DisplayName);
        Assert.Equal(@"C:\Work", parsed.WorkingDirectory);
        Assert.Equal("DevBox", parsed.SandboxName);
        Assert.Equal(WsbSandboxType.HyperV, parsed.SandboxType);
        Assert.Equal(WsbToggleValue.Disable, parsed.SilentMode);
        Assert.Equal(@"C:\Temp\exit.json", parsed.ExitInfoPath);
    }

    [Fact]
    public void SandboxPolicyService_InternalRegistryCatalog_ExportsDWordAndStringValuesToReg()
    {
        var policies = SandboxPolicyService.CreatePolicyCatalog();
        var internalSettings = SandboxPolicyService.CreateInternalRegistryCatalog();

        Assert.Equal(7, internalSettings.Count);
        internalSettings.Single(s => s.Id == "DisableStoreApp").DesiredDWordState = PolicyState.Enabled;
        internalSettings.Single(s => s.Id == "DebugTraceWprpPath").DesiredStringValue = @"C:\SandboxDebug\Wprp\SandboxTrace.wprp";
        internalSettings.Single(s => s.Id == "DevelopmentMode").DesiredDWordState = PolicyState.Enabled;

        var reg = SandboxPolicyService.GenerateRegFileContent(policies, internalSettings);

        Assert.Contains(@"[HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows Sandbox\Policy]", reg);
        Assert.Contains("\"DisableStoreApp\"=dword:00000001", reg);
        Assert.Contains("\"DebugTraceWprpPath\"=\"C:\\\\SandboxDebug\\\\Wprp\\\\SandboxTrace.wprp\"", reg);
        Assert.Contains(@"[HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Containers\CmService\Policy]", reg);
        Assert.Contains("\"DevelopmentMode\"=dword:00000001", reg);
    }

    [Fact]
    public void WsbSerializer_DisableSmartAppControlInSandbox_SerializesAndRoundTripsCleanly()
    {
        var config = new WsbConfiguration
        {
            DisableSmartAppControlInSandbox = true
        };

        var xml = WsbSerializer.Serialize(config);
        Assert.Contains("VerifiedAndReputablePolicyState", xml);
        Assert.Contains("&amp;&amp; CiTool.exe -r", xml);

        var parsed = WsbSerializer.Deserialize(xml);
        Assert.True(parsed.DisableSmartAppControlInSandbox);
        Assert.Equal(string.Empty, parsed.LogonCommand);

        var summary = WsbSerializer.BuildReadableSummary(parsed);
        Assert.Contains("Smart App Control inside Sandbox", summary.DisabledItems);
    }

    [Fact]
    public void WsbSerializer_ChainsAllGuestStartupTweaksAndCustomCommand_AndRoundTrips()
    {
        var config = new WsbConfiguration
        {
            DisableSmartAppControlInSandbox = true,
            DisableSmartScreenInSandbox = true,
            DisableDefenderInSandbox = true,
            ExplorerPowerUserInSandbox = true,
            ChainStartupCommands = true,
            LogonCommand = "notepad.exe"
        };

        var xml = WsbSerializer.Serialize(config);
        Assert.Contains("VerifiedAndReputablePolicyState", xml);
        Assert.Contains("EnableSmartScreen", xml);
        Assert.Contains("Set-MpPreference", xml);
        Assert.Contains("HideFileExt", xml);
        Assert.Contains("notepad.exe", xml);

        var parsed = WsbSerializer.Deserialize(xml);
        Assert.True(parsed.DisableSmartAppControlInSandbox);
        Assert.True(parsed.DisableSmartScreenInSandbox);
        Assert.True(parsed.DisableDefenderInSandbox);
        Assert.True(parsed.ExplorerPowerUserInSandbox);
        Assert.Equal("notepad.exe", parsed.LogonCommand);
    }

    [Fact]
    public void WsbSerializer_Validate_WarnsWhenMemoryExceeds75PercentOfHostRam()
    {
        var config = new WsbConfiguration
        {
            UseCustomMemory = true,
            MemoryInMB = 14000
        };

        var diagnostics = WsbSerializer.Validate(config, localPolicies: null, hostTotalMemoryMb: 16384);
        Assert.Contains(diagnostics, d => d.Setting == "Host RAM Guardrail" && d.Severity == DiagnosticSeverity.Warning);
    }

    [Fact]
    public void WsbCliService_ParsesListAndIpJson()
    {
        const string listJson = """
        {
          "WindowsSandboxEnvironments": [
            { "Id": "9fd14cc3-6809-4c2d-aecf-7e13d4458fea" }
          ]
        }
        """;
        const string ipJson = """
        {
          "Networks": [
            { "IpV4Address": "172.31.192.193" }
          ]
        }
        """;

        var ids = WsbCliService.ParseListJson(listJson);
        Assert.Single(ids);
        Assert.Equal("9fd14cc3-6809-4c2d-aecf-7e13d4458fea", ids[0]);
        Assert.Equal("172.31.192.193", WsbCliService.ParseIpJson(ipJson));
    }

    [Fact]
    public void ProfileLibraryService_SavesListsDuplicatesAndDeletesProfiles()
    {
        var tempDir = Path.Combine(Path.GetTempPath(), $"KotsProfiles_{Guid.NewGuid():N}");
        try
        {
            var xml = WsbSerializer.Serialize(new WsbConfiguration { Networking = WsbToggleValue.Disable });
            var saved = ProfileLibraryService.SaveProfile("Malware Lab", xml, tempDir);
            Assert.True(File.Exists(saved));

            var copy = ProfileLibraryService.DuplicateProfile(saved, tempDir);
            Assert.True(File.Exists(copy));

            var listed = ProfileLibraryService.ListProfiles(tempDir);
            Assert.Equal(2, listed.Count);

            ProfileLibraryService.DeleteProfile(copy);
            Assert.Single(ProfileLibraryService.ListProfiles(tempDir));
        }
        finally
        {
            if (Directory.Exists(tempDir)) Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void SandboxPolicyService_ExportsPowerShellScriptAndIntuneCsv()
    {
        var policies = SandboxPolicyService.CreatePolicyCatalog();
        policies.Single(p => p.PolicyName == "AllowNetworking").DesiredState = PolicyState.Disabled;
        policies.Single(p => p.PolicyName == "AllowVGPU").DesiredState = PolicyState.Enabled;

        var ps1 = SandboxPolicyService.GeneratePowerShellDeploymentScript(policies);
        Assert.Contains("#Requires -RunAsAdministrator", ps1);
        Assert.Contains("Set-ItemProperty -Path $policyPath -Name 'AllowNetworking' -Value 0 -Type DWord", ps1);
        Assert.Contains("Set-ItemProperty -Path $policyPath -Name 'AllowVGPU' -Value 1 -Type DWord", ps1);

        var csv = SandboxPolicyService.GenerateIntuneOmaUriCsv(policies);
        Assert.Contains("PolicyName,FriendlyName,OMA-URI,DataType,DesiredValue,LiveValue,ApplicableOS", csv);
        Assert.Contains("./Device/Vendor/MSFT/Policy/Config/WindowsSandbox/AllowNetworking", csv);
    }
}
