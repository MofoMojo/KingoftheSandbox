using System.Collections.ObjectModel;
using System.ComponentModel;
using System.IO;
using System.Runtime.CompilerServices;

namespace KingoftheSandbox.Models;

public enum WsbToggleValue
{
    Default,
    Enable,
    Disable
}

public enum WsbRdpTransport
{
    Default,
    NamedPipe,
    Local,
    TCP
}

public enum WsbSandboxType
{
    Default,
    HyperV,
    Process
}

public enum DiagnosticSeverity
{
    Info,
    Warning,
    Error
}

public sealed record ValidationDiagnostic(
    DiagnosticSeverity Severity,
    string Setting,
    string Message);

public sealed class MappedFolderEntry : INotifyPropertyChanged
{
    private string _hostFolder = string.Empty;
    private string _sandboxFolder = string.Empty;
    private bool _readOnly = true;

    public string HostFolder
    {
        get => _hostFolder;
        set
        {
            if (_hostFolder == value) return;
            _hostFolder = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HostFolderStatus));
            OnPropertyChanged(nameof(HostFolderExists));
        }
    }

    public string SandboxFolder
    {
        get => _sandboxFolder;
        set
        {
            if (_sandboxFolder == value) return;
            _sandboxFolder = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(EffectiveSandboxFolder));
        }
    }

    public bool ReadOnly
    {
        get => _readOnly;
        set
        {
            if (_readOnly == value) return;
            _readOnly = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(AccessLabel));
        }
    }

    public string AccessLabel => ReadOnly ? "Read-Only" : "Read / Write (Persists to Host)";

    public string EffectiveSandboxFolder
    {
        get
        {
            if (!string.IsNullOrWhiteSpace(SandboxFolder))
                return SandboxFolder.Trim();

            var folderName = string.IsNullOrWhiteSpace(HostFolder)
                ? "<FolderName>"
                : Path.GetFileName(HostFolder.TrimEnd('\\', '/'));

            return $@"C:\Users\WDAGUtilityAccount\Desktop\{folderName}";
        }
    }

    public bool HostFolderExists
    {
        get
        {
            if (string.IsNullOrWhiteSpace(HostFolder)) return false;
            var expanded = Environment.ExpandEnvironmentVariables(HostFolder.Trim());
            return Directory.Exists(expanded);
        }
    }

    public string HostFolderStatus
    {
        get
        {
            if (string.IsNullOrWhiteSpace(HostFolder))
                return "Required: specify an existing host folder path.";
            var expanded = Environment.ExpandEnvironmentVariables(HostFolder.Trim());
            if (Directory.Exists(expanded))
                return HostFolder.Contains('%')
                    ? $"Exists (expands to {expanded})"
                    : "Host folder exists";
            return "Warning: folder does not currently exist on host (Sandbox will fail to start).";
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed class WsbConfiguration : INotifyPropertyChanged
{
    private WsbToggleValue _vGpu = WsbToggleValue.Default;
    private WsbToggleValue _networking = WsbToggleValue.Default;
    private WsbToggleValue _audioInput = WsbToggleValue.Default;
    private WsbToggleValue _videoInput = WsbToggleValue.Default;
    private WsbToggleValue _protectedClient = WsbToggleValue.Default;
    private WsbToggleValue _printerRedirection = WsbToggleValue.Default;
    private WsbToggleValue _clipboardRedirection = WsbToggleValue.Default;
    private bool _useCustomMemory;
    private int _memoryInMB = 4096;
    private string _logonCommand = string.Empty;
    private bool _disableSmartAppControlInSandbox;
    private bool _disableSmartScreenInSandbox;
    private bool _disableDefenderInSandbox;
    private bool _explorerPowerUserInSandbox;
    private bool _chainStartupCommands = true;

    // Advanced / Undocumented settings mined from WindowsSandbox.exe & SandboxCommon.dll
    private WsbToggleValue _smartCardRedirection = WsbToggleValue.Default;
    private WsbToggleValue _fullScreenMode = WsbToggleValue.Default;
    private bool _useTargetDisplay;
    private int _targetDisplay;
    private WsbRdpTransport _rdpTransport = WsbRdpTransport.Default;
    private WsbToggleValue _railMode = WsbToggleValue.Default;
    private WsbToggleValue _rebootSupport = WsbToggleValue.Default;
    private WsbToggleValue _persistenceSupport = WsbToggleValue.Default;
    private string _accountUser = string.Empty;
    private string _accountPassword = string.Empty;
    private bool _useStorageConfiguration;
    private string _storagePath = string.Empty;
    private int _diskSizeInMB = 40960;
    private WsbToggleValue _diskEncryption = WsbToggleValue.Default;
    private string _displayName = string.Empty;
    private string _workingDirectory = string.Empty;
    private string _sandboxName = string.Empty;
    private WsbSandboxType _sandboxType = WsbSandboxType.Default;
    private WsbToggleValue _silentMode = WsbToggleValue.Default;
    private string _exitInfoPath = string.Empty;

    public WsbToggleValue VGpu
    {
        get => _vGpu;
        set { if (_vGpu != value) { _vGpu = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue Networking
    {
        get => _networking;
        set { if (_networking != value) { _networking = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue AudioInput
    {
        get => _audioInput;
        set { if (_audioInput != value) { _audioInput = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue VideoInput
    {
        get => _videoInput;
        set { if (_videoInput != value) { _videoInput = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue ProtectedClient
    {
        get => _protectedClient;
        set { if (_protectedClient != value) { _protectedClient = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue PrinterRedirection
    {
        get => _printerRedirection;
        set { if (_printerRedirection != value) { _printerRedirection = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue ClipboardRedirection
    {
        get => _clipboardRedirection;
        set { if (_clipboardRedirection != value) { _clipboardRedirection = value; OnPropertyChanged(); } }
    }

    public bool UseCustomMemory
    {
        get => _useCustomMemory;
        set { if (_useCustomMemory != value) { _useCustomMemory = value; OnPropertyChanged(); } }
    }

    public int MemoryInMB
    {
        get => _memoryInMB;
        set { if (_memoryInMB != value) { _memoryInMB = value; OnPropertyChanged(); } }
    }

    public string LogonCommand
    {
        get => _logonCommand;
        set { if (_logonCommand != value) { _logonCommand = value; OnPropertyChanged(); } }
    }

    public bool DisableSmartAppControlInSandbox
    {
        get => _disableSmartAppControlInSandbox;
        set { if (_disableSmartAppControlInSandbox != value) { _disableSmartAppControlInSandbox = value; OnPropertyChanged(); } }
    }

    public bool DisableSmartScreenInSandbox
    {
        get => _disableSmartScreenInSandbox;
        set { if (_disableSmartScreenInSandbox != value) { _disableSmartScreenInSandbox = value; OnPropertyChanged(); } }
    }

    public bool DisableDefenderInSandbox
    {
        get => _disableDefenderInSandbox;
        set { if (_disableDefenderInSandbox != value) { _disableDefenderInSandbox = value; OnPropertyChanged(); } }
    }

    public bool ExplorerPowerUserInSandbox
    {
        get => _explorerPowerUserInSandbox;
        set { if (_explorerPowerUserInSandbox != value) { _explorerPowerUserInSandbox = value; OnPropertyChanged(); } }
    }

    public bool ChainStartupCommands
    {
        get => _chainStartupCommands;
        set { if (_chainStartupCommands != value) { _chainStartupCommands = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue SmartCardRedirection
    {
        get => _smartCardRedirection;
        set { if (_smartCardRedirection != value) { _smartCardRedirection = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue FullScreenMode
    {
        get => _fullScreenMode;
        set { if (_fullScreenMode != value) { _fullScreenMode = value; OnPropertyChanged(); } }
    }

    public bool UseTargetDisplay
    {
        get => _useTargetDisplay;
        set { if (_useTargetDisplay != value) { _useTargetDisplay = value; OnPropertyChanged(); } }
    }

    public int TargetDisplay
    {
        get => _targetDisplay;
        set { if (_targetDisplay != value) { _targetDisplay = value; OnPropertyChanged(); } }
    }

    public WsbRdpTransport RdpTransport
    {
        get => _rdpTransport;
        set { if (_rdpTransport != value) { _rdpTransport = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue RailMode
    {
        get => _railMode;
        set { if (_railMode != value) { _railMode = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue RebootSupport
    {
        get => _rebootSupport;
        set { if (_rebootSupport != value) { _rebootSupport = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue PersistenceSupport
    {
        get => _persistenceSupport;
        set { if (_persistenceSupport != value) { _persistenceSupport = value; OnPropertyChanged(); } }
    }

    public string AccountUser
    {
        get => _accountUser;
        set { if (_accountUser != value) { _accountUser = value; OnPropertyChanged(); } }
    }

    public string AccountPassword
    {
        get => _accountPassword;
        set { if (_accountPassword != value) { _accountPassword = value; OnPropertyChanged(); } }
    }

    public bool UseStorageConfiguration
    {
        get => _useStorageConfiguration;
        set { if (_useStorageConfiguration != value) { _useStorageConfiguration = value; OnPropertyChanged(); } }
    }

    public string StoragePath
    {
        get => _storagePath;
        set { if (_storagePath != value) { _storagePath = value; OnPropertyChanged(); } }
    }

    public int DiskSizeInMB
    {
        get => _diskSizeInMB;
        set { if (_diskSizeInMB != value) { _diskSizeInMB = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue DiskEncryption
    {
        get => _diskEncryption;
        set { if (_diskEncryption != value) { _diskEncryption = value; OnPropertyChanged(); } }
    }

    public string DisplayName
    {
        get => _displayName;
        set { if (_displayName != value) { _displayName = value; OnPropertyChanged(); } }
    }

    public string WorkingDirectory
    {
        get => _workingDirectory;
        set { if (_workingDirectory != value) { _workingDirectory = value; OnPropertyChanged(); } }
    }

    public string SandboxName
    {
        get => _sandboxName;
        set { if (_sandboxName != value) { _sandboxName = value; OnPropertyChanged(); } }
    }

    public WsbSandboxType SandboxType
    {
        get => _sandboxType;
        set { if (_sandboxType != value) { _sandboxType = value; OnPropertyChanged(); } }
    }

    public WsbToggleValue SilentMode
    {
        get => _silentMode;
        set { if (_silentMode != value) { _silentMode = value; OnPropertyChanged(); } }
    }

    public string ExitInfoPath
    {
        get => _exitInfoPath;
        set { if (_exitInfoPath != value) { _exitInfoPath = value; OnPropertyChanged(); } }
    }

    public ObservableCollection<MappedFolderEntry> MappedFolders { get; } = new();

    public void ResetToDefaults()
    {
        VGpu = WsbToggleValue.Default;
        Networking = WsbToggleValue.Default;
        AudioInput = WsbToggleValue.Default;
        VideoInput = WsbToggleValue.Default;
        ProtectedClient = WsbToggleValue.Default;
        PrinterRedirection = WsbToggleValue.Default;
        ClipboardRedirection = WsbToggleValue.Default;
        UseCustomMemory = false;
        MemoryInMB = 4096;
        LogonCommand = string.Empty;
        DisableSmartAppControlInSandbox = false;
        DisableSmartScreenInSandbox = false;
        DisableDefenderInSandbox = false;
        ExplorerPowerUserInSandbox = false;
        ChainStartupCommands = true;
        SmartCardRedirection = WsbToggleValue.Default;
        FullScreenMode = WsbToggleValue.Default;
        UseTargetDisplay = false;
        TargetDisplay = 0;
        RdpTransport = WsbRdpTransport.Default;
        RailMode = WsbToggleValue.Default;
        RebootSupport = WsbToggleValue.Default;
        PersistenceSupport = WsbToggleValue.Default;
        AccountUser = string.Empty;
        AccountPassword = string.Empty;
        UseStorageConfiguration = false;
        StoragePath = string.Empty;
        DiskSizeInMB = 40960;
        DiskEncryption = WsbToggleValue.Default;
        DisplayName = string.Empty;
        WorkingDirectory = string.Empty;
        SandboxName = string.Empty;
        SandboxType = WsbSandboxType.Default;
        SilentMode = WsbToggleValue.Default;
        ExitInfoPath = string.Empty;
        MappedFolders.Clear();
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
