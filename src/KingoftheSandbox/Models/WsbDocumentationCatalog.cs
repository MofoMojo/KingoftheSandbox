namespace KingoftheSandbox.Models;

public sealed record WsbSettingInfo(
    string Key,
    string DisplayName,
    string XmlTag,
    string Summary,
    bool DefaultIsEnabled,
    string DefaultMeaning,
    string EnableMeaning,
    string DisableMeaning,
    string? SecurityNote = null,
    string? RelatedPolicyName = null);

public static class WsbDocumentationCatalog
{
    public static WsbSettingInfo VGpu { get; } = new(
        Key: "vGPU",
        DisplayName: "Virtualized GPU (vGPU)",
        XmlTag: "<vGPU>",
        Summary: "Enables or disables hardware-accelerated virtualized GPU sharing with the sandbox.",
        DefaultIsEnabled: true,
        DefaultMeaning: "Default: Enabled on non-Arm64 devices (uses host GPU virtualization).",
        EnableMeaning: "Enable: Shares the host GPU with the sandbox for faster graphics rendering.",
        DisableMeaning: "Disable: Uses Windows Advanced Rasterization Platform (WARP) software rendering, which is slower but reduces GPU driver attack surface.",
        SecurityNote: "Enabling virtualized GPU can potentially increase the attack surface of the sandbox.",
        RelatedPolicyName: "AllowVGPU");

    public static WsbSettingInfo Networking { get; } = new(
        Key: "Networking",
        DisplayName: "Networking",
        XmlTag: "<Networking>",
        Summary: "Enables or disables network access inside the sandbox via the Hyper-V default virtual switch.",
        DefaultIsEnabled: true,
        DefaultMeaning: "Default: Enabled. Creates a virtual switch on the host and connects the sandbox via a virtual NIC.",
        EnableMeaning: "Enable: Grants network/internet access to the sandbox through the Hyper-V default switch.",
        DisableMeaning: "Disable: Completely isolates the sandbox from all network access to minimize attack surface.",
        SecurityNote: "Networking is enabled by default and can expose untrusted applications to your internal network. Disable it when inspecting untrusted files.",
        RelatedPolicyName: "AllowNetworking");

    public static WsbSettingInfo ProtectedClient { get; } = new(
        Key: "ProtectedClient",
        DisplayName: "Protected Client Mode",
        XmlTag: "<ProtectedClient>",
        Summary: "Adds an extra security boundary by running the sandbox RDP client inside AppContainer Isolation (Credential, Device, File, Network, Process, and Window isolation).",
        DefaultIsEnabled: false,
        DefaultMeaning: "Default: Disabled. Runs in standard mode without extra AppContainer isolation on the RDP session.",
        EnableMeaning: "Enable: Runs Windows Sandbox inside AppContainer Isolation for hardened RDP session security.",
        DisableMeaning: "Disable: Runs Windows Sandbox in standard mode without extra RDP client mitigations.",
        SecurityNote: "Enabling Protected Client mode may restrict your ability to copy/paste files in and out of the sandbox.");

    public static WsbSettingInfo AudioInput { get; } = new(
        Key: "AudioInput",
        DisplayName: "Audio Input (Microphone)",
        XmlTag: "<AudioInput>",
        Summary: "Controls whether the host's microphone input is shared into the sandbox.",
        DefaultIsEnabled: true,
        DefaultMeaning: "Default: Enabled. The sandbox can receive microphone input from the host.",
        EnableMeaning: "Enable: Shares host microphone input into the sandbox (required for apps using audio capture).",
        DisableMeaning: "Disable: Blocks host microphone input from entering the sandbox.",
        SecurityNote: "Exposing host audio input to the container may have privacy and security implications.",
        RelatedPolicyName: "AllowAudioInput");

    public static WsbSettingInfo VideoInput { get; } = new(
        Key: "VideoInput",
        DisplayName: "Video Input (Webcam)",
        XmlTag: "<VideoInput>",
        Summary: "Controls whether the host's webcam/video input is shared into the sandbox.",
        DefaultIsEnabled: false,
        DefaultMeaning: "Default: Disabled. Host webcam is not shared with the sandbox.",
        EnableMeaning: "Enable: Shares host webcam/video input into the sandbox.",
        DisableMeaning: "Disable: Blocks host video input. Apps requiring a camera may not function.",
        SecurityNote: "Exposing host video input to the container may have privacy and security implications.",
        RelatedPolicyName: "AllowVideoInput");

    public static WsbSettingInfo PrinterRedirection { get; } = new(
        Key: "PrinterRedirection",
        DisplayName: "Printer Redirection",
        XmlTag: "<PrinterRedirection>",
        Summary: "Controls whether host printers are shared into the sandbox.",
        DefaultIsEnabled: false,
        DefaultMeaning: "Default: Disabled. The sandbox cannot view or use host printers.",
        EnableMeaning: "Enable: Shares host printers into the sandbox.",
        DisableMeaning: "Disable: Prevents the sandbox from seeing or printing to host printers.",
        SecurityNote: "Keep disabled unless you explicitly need to print from inside the sandbox.",
        RelatedPolicyName: "AllowPrinterRedirection");

    public static WsbSettingInfo ClipboardRedirection { get; } = new(
        Key: "ClipboardRedirection",
        DisplayName: "Clipboard Redirection",
        XmlTag: "<ClipboardRedirection>",
        Summary: "Controls whether the host clipboard is shared with the sandbox for copying and pasting text and files.",
        DefaultIsEnabled: true,
        DefaultMeaning: "Default: Enabled. Copy/paste of text and files between host and sandbox is permitted.",
        EnableMeaning: "Enable: Permits bidirectional clipboard sharing (text and files) with the host.",
        DisableMeaning: "Disable: Restricts copy/paste in and out of the sandbox.",
        SecurityNote: "With clipboard redirection enabled, apps inside the sandbox can read or write clipboard contents.",
        RelatedPolicyName: "AllowClipboardRedirection");

    public static string MemoryExplanation =>
        "Specifies the maximum memory (in MB) assigned to Windows Sandbox via <MemoryInMB>. " +
        "When omitted, Windows Sandbox uses a default maximum capacity of 4096 MB (4 GB). " +
        "If the specified value is insufficient to boot, Windows Sandbox automatically increases it to the required minimum of 2048 MB.";

    public static string MappedFoldersExplanation =>
        "Shares host directories into the sandbox via <MappedFolders>. Folders are mapped BEFORE <LogonCommand> executes. " +
        "HostFolder must already exist on the host (relative paths are not supported; environment variables like %USERPROFILE% are supported starting in Windows 11 23H2). " +
        "If SandboxFolder is omitted, the folder maps to C:\\Users\\WDAGUtilityAccount\\Desktop\\<FolderName>. " +
        "WARNING: Changes written to a mapped folder with ReadOnly=false persist on your host after the sandbox closes.";

    public static string LogonCommandExplanation =>
        "Specifies one or more commands inside <LogonCommand><Command>...</Command></LogonCommand> that run automatically after the sandbox logs on under WDAGUtilityAccount (or AccountUser). " +
        "Official docs document a single <Command>, while SandboxCommon.dll supports multiple <Command> elements — enter one command per line. " +
        "For complex setups, place steps in a script (.cmd/.ps1), map its host folder via <MappedFolders> (ReadOnly=true), and invoke it here.";

    public static string AdvancedWsbDisclaimer =>
        "These parameters were mined directly from WindowsSandbox.exe and SandboxCommon.dll. They are NOT officially documented on Microsoft Learn, are omitted from XML unless set, and some may be gated by Windows build, Store-app vs inbox launcher, or DevelopmentMode.";

    public static string DescribeSelection(WsbSettingInfo info, WsbToggleValue value) => value switch
    {
        WsbToggleValue.Enable => info.EnableMeaning,
        WsbToggleValue.Disable => info.DisableMeaning,
        _ => info.DefaultMeaning
    };

    public static bool IsEffectivelyEnabled(WsbSettingInfo info, WsbToggleValue value) => value switch
    {
        WsbToggleValue.Enable => true,
        WsbToggleValue.Disable => false,
        _ => info.DefaultIsEnabled
    };
}
