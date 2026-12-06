using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Input;
using KingoftheSandbox.Models;
using KingoftheSandbox.Services;
using Microsoft.Win32;

namespace KingoftheSandbox.ViewModels;

public sealed class MainViewModel : INotifyPropertyChanged
{
    private int _selectedTabIndex;
    private string? _currentWsbFilePath;
    private bool _hasUnsavedWsbChanges;
    private bool _suppressDirtyTracking;
    private bool _includeDefaultXmlTags;
    private string _xmlPreview = string.Empty;
    private string _statusMessage = "Ready.";
    private WsbReadableSummary _wsbSummary;
    private PolicyReadableSummary _policySummary;
    private bool _isElevated;
    private long _hostTotalMemoryMB;
    private bool _isWindowsSandboxInstalled;

    // Tab 2 — Profiles & Shell Integration
    private string _newProfileName = string.Empty;
    private bool _isExplorerContextMenuRegistered;

    // Tab 3 — Live Sandboxes (wsb.exe)
    private bool _isWsbCliAvailable;
    private RunningSandboxInfo? _selectedRunningSandbox;
    private string _hotShareHostPath = string.Empty;
    private string _hotShareSandboxPath = string.Empty;
    private bool _hotShareAllowWrite;
    private string _liveExecCommandText = "whoami";
    private string _liveExecWorkingDir = string.Empty;
    private string _liveExecRunAs = "ExistingLogin";
    private string _liveExecOutput = "Select a running sandbox and run a command to see output here.";
    private bool _isLiveSandboxBusy;

    public MainViewModel()
    {
        IsElevated = SandboxPolicyService.IsRunningAsAdministrator();
        HostTotalMemoryMB = SandboxPolicyService.GetHostTotalMemoryMB();
        IsWindowsSandboxInstalled = SandboxPolicyService.IsWindowsSandboxFeatureInstalled();
        IsWsbCliAvailable = WsbCliService.IsAvailable();
        IsExplorerContextMenuRegistered = ProfileLibraryService.IsExplorerContextMenuRegistered();

        Config = new WsbConfiguration();
        Config.PropertyChanged += OnConfigChanged;
        Config.MappedFolders.CollectionChanged += OnMappedFoldersChanged;

        Policies = new ObservableCollection<SandboxPolicyItem>(SandboxPolicyService.CreatePolicyCatalog());
        foreach (var policy in Policies)
        {
            policy.PropertyChanged += OnPolicyChanged;
        }

        InternalRegistrySettings = new ObservableCollection<InternalRegistrySetting>(SandboxPolicyService.CreateInternalRegistryCatalog());
        foreach (var setting in InternalRegistrySettings)
        {
            setting.PropertyChanged += OnInternalSettingChanged;
        }

        RelatedHostDiagnostics = new ObservableCollection<RelatedHostDiagnostic>();
        ValidationDiagnostics = new ObservableCollection<ValidationDiagnostic>();
        SavedProfiles = new ObservableCollection<SavedProfileInfo>();
        RunningSandboxes = new ObservableCollection<RunningSandboxInfo>();

        // Commands — Tab 1: WSB Builder
        NewWsbCommand = new RelayCommand(NewWsb);
        OpenWsbCommand = new RelayCommand(OpenWsb);
        SaveWsbCommand = new RelayCommand(SaveWsb);
        SaveWsbAsCommand = new RelayCommand(SaveWsbAs);
        CopyXmlCommand = new RelayCommand(CopyXml);
        StartWithOpenWsbFileCommand = new RelayCommand(StartWithOpenWsbFile, () => HasOpenWsbFile);
        LaunchSandboxCommand = new RelayCommand(LaunchSandbox);
        AddMappedFolderCommand = new RelayCommand(AddMappedFolder);
        RemoveMappedFolderCommand = new RelayCommand(RemoveMappedFolder);
        BrowseHostFolderCommand = new RelayCommand(BrowseHostFolder);
        ApplyPresetDefaultCommand = new RelayCommand(ApplyPresetDefault);
        ApplyPresetHardenedCommand = new RelayCommand(ApplyPresetHardened);
        ApplyPresetGlovesOffCommand = new RelayCommand(ApplyPresetGlovesOff);
        ApplyPresetDevCommand = new RelayCommand(ApplyPresetDev);

        // Commands — Tab 2: Profiles & Shortcuts
        RefreshProfilesCommand = new RelayCommand(RefreshProfiles);
        SaveCurrentAsProfileCommand = new RelayCommand(SaveCurrentAsProfile);
        LoadProfileCommand = new RelayCommand(LoadProfile);
        LaunchProfileCommand = new RelayCommand(LaunchProfile);
        DuplicateProfileCommand = new RelayCommand(DuplicateProfile);
        DeleteProfileCommand = new RelayCommand(DeleteProfile);
        OpenProfilesFolderCommand = new RelayCommand(OpenProfilesFolder);
        RegisterContextMenuCommand = new RelayCommand(RegisterContextMenu);
        UnregisterContextMenuCommand = new RelayCommand(UnregisterContextMenu);

        // Commands — Tab 3: Live Sandboxes (wsb.exe)
        RefreshRunningSandboxesCommand = new RelayCommand(async () => await RefreshRunningSandboxesAsync(), () => IsWsbCliAvailable && !IsLiveSandboxBusy);
        ConnectRunningSandboxCommand = new RelayCommand(async () => await ConnectRunningSandboxAsync(), () => SelectedRunningSandbox is not null && !IsLiveSandboxBusy);
        StopRunningSandboxCommand = new RelayCommand(async () => await StopRunningSandboxAsync(), () => SelectedRunningSandbox is not null && !IsLiveSandboxBusy);
        BrowseHotShareFolderCommand = new RelayCommand(BrowseHotShareFolder);
        HotShareFolderCommand = new RelayCommand(async () => await HotShareFolderAsync(), () => SelectedRunningSandbox is not null && !string.IsNullOrWhiteSpace(HotShareHostPath) && !IsLiveSandboxBusy);
        ExecuteInRunningSandboxCommand = new RelayCommand(async () => await ExecuteInRunningSandboxAsync(), () => SelectedRunningSandbox is not null && !string.IsNullOrWhiteSpace(LiveExecCommandText) && !IsLiveSandboxBusy);

        // Commands — Tab 4: Local Policies & Host
        RefreshPoliciesCommand = new RelayCommand(RefreshPolicies);
        ApplyPoliciesCommand = new RelayCommand(ApplyPolicies);
        ResetPoliciesToNotConfiguredCommand = new RelayCommand(ResetPoliciesToNotConfigured);
        BackupLivePoliciesCommand = new RelayCommand(BackupLivePolicies);
        ExportRegFileCommand = new RelayCommand(ExportRegFile);
        ExportPowerShellScriptCommand = new RelayCommand(ExportPowerShellScript);
        ExportIntuneCsvCommand = new RelayCommand(ExportIntuneCsv);
        EnableWindowsSandboxFeatureCommand = new RelayCommand(EnableWindowsSandboxFeature);
        RestartAsAdminCommand = new RelayCommand(RestartAsAdmin);

        _wsbSummary = WsbSerializer.BuildReadableSummary(Config);
        _policySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);

        RefreshPolicies();
        RefreshProfiles();
        RefreshWsbDerivedState();
        if (IsWsbCliAvailable)
        {
            _ = RefreshRunningSandboxesAsync();
        }
    }

    public WsbConfiguration Config { get; }
    public ObservableCollection<SandboxPolicyItem> Policies { get; }
    public ObservableCollection<InternalRegistrySetting> InternalRegistrySettings { get; }
    public ObservableCollection<RelatedHostDiagnostic> RelatedHostDiagnostics { get; }
    public ObservableCollection<ValidationDiagnostic> ValidationDiagnostics { get; }
    public ObservableCollection<SavedProfileInfo> SavedProfiles { get; }
    public ObservableCollection<RunningSandboxInfo> RunningSandboxes { get; }

    public int SelectedTabIndex
    {
        get => _selectedTabIndex;
        set { if (_selectedTabIndex != value) { _selectedTabIndex = value; OnPropertyChanged(); } }
    }

    public long HostTotalMemoryMB
    {
        get => _hostTotalMemoryMB;
        private set
        {
            if (_hostTotalMemoryMB == value) return;
            _hostTotalMemoryMB = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HostMemoryHintText));
        }
    }

    public string HostMemoryHintText => HostTotalMemoryMB > 0
        ? $"Host RAM: {HostTotalMemoryMB:N0} MB ({HostTotalMemoryMB / 1024.0:F1} GB) — Recommended max: {(long)(HostTotalMemoryMB * 0.75):N0} MB"
        : "Host RAM: Unknown";

    public bool IsWindowsSandboxInstalled
    {
        get => _isWindowsSandboxInstalled;
        private set { if (_isWindowsSandboxInstalled != value) { _isWindowsSandboxInstalled = value; OnPropertyChanged(); } }
    }

    // Tab 2 Properties
    public string ProfilesDirectoryPath => ProfileLibraryService.GetDefaultProfilesDirectory();

    public string NewProfileName
    {
        get => _newProfileName;
        set { if (_newProfileName != value) { _newProfileName = value; OnPropertyChanged(); } }
    }

    public bool IsExplorerContextMenuRegistered
    {
        get => _isExplorerContextMenuRegistered;
        private set
        {
            if (_isExplorerContextMenuRegistered == value) return;
            _isExplorerContextMenuRegistered = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ExplorerContextMenuStatusText));
        }
    }

    public string ExplorerContextMenuStatusText => IsExplorerContextMenuRegistered
        ? "Registered: Right-clicking any .wsb file shows 'Edit in KingoftheSandbox'."
        : "Not registered (per-user HKCU — no Administrator rights required).";

    public string ProfilesSummaryText =>
        $"Saved Profiles: {SavedProfiles.Count}  |  Folder: {ProfilesDirectoryPath}  |  Explorer Context Menu: {(IsExplorerContextMenuRegistered ? "Registered" : "Not Registered")}";

    // Tab 3 Properties
    public bool IsWsbCliAvailable
    {
        get => _isWsbCliAvailable;
        private set
        {
            if (_isWsbCliAvailable == value) return;
            _isWsbCliAvailable = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(WsbCliStatusText));
        }
    }

    public string WsbCliStatusText => IsWsbCliAvailable
        ? "wsb.exe CLI Detected (Windows 11 24H2+ Live Control Ready)"
        : "wsb.exe CLI Not Found (Requires Windows 11 24H2+ Windows Sandbox)";

    public RunningSandboxInfo? SelectedRunningSandbox
    {
        get => _selectedRunningSandbox;
        set
        {
            if (_selectedRunningSandbox == value) return;
            _selectedRunningSandbox = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveSandboxSummaryText));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public string HotShareHostPath
    {
        get => _hotShareHostPath;
        set { if (_hotShareHostPath != value) { _hotShareHostPath = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }
    }

    public string HotShareSandboxPath
    {
        get => _hotShareSandboxPath;
        set { if (_hotShareSandboxPath != value) { _hotShareSandboxPath = value; OnPropertyChanged(); } }
    }

    public bool HotShareAllowWrite
    {
        get => _hotShareAllowWrite;
        set { if (_hotShareAllowWrite != value) { _hotShareAllowWrite = value; OnPropertyChanged(); } }
    }

    public string LiveExecCommandText
    {
        get => _liveExecCommandText;
        set { if (_liveExecCommandText != value) { _liveExecCommandText = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }
    }

    public string LiveExecWorkingDir
    {
        get => _liveExecWorkingDir;
        set { if (_liveExecWorkingDir != value) { _liveExecWorkingDir = value; OnPropertyChanged(); } }
    }

    public string LiveExecRunAs
    {
        get => _liveExecRunAs;
        set { if (_liveExecRunAs != value) { _liveExecRunAs = value; OnPropertyChanged(); } }
    }

    public string LiveExecOutput
    {
        get => _liveExecOutput;
        private set { if (_liveExecOutput != value) { _liveExecOutput = value; OnPropertyChanged(); } }
    }

    public bool IsLiveSandboxBusy
    {
        get => _isLiveSandboxBusy;
        private set { if (_isLiveSandboxBusy != value) { _isLiveSandboxBusy = value; OnPropertyChanged(); CommandManager.InvalidateRequerySuggested(); } }
    }

    public string LiveSandboxSummaryText =>
        $"wsb.exe: {(IsWsbCliAvailable ? "Available" : "Unavailable")}  |  Running Sandboxes: {RunningSandboxes.Count}" +
        (SelectedRunningSandbox is not null ? $"  |  Selected: {SelectedRunningSandbox.Id} (IP: {SelectedRunningSandbox.IpAddress})" : "  |  Selected: None");

    public string? CurrentWsbFilePath
    {
        get => _currentWsbFilePath;
        private set
        {
            if (_currentWsbFilePath == value) return;
            _currentWsbFilePath = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasOpenWsbFile));
            OnPropertyChanged(nameof(CurrentWsbDisplayName));
            CommandManager.InvalidateRequerySuggested();
        }
    }

    public bool HasOpenWsbFile =>
        !string.IsNullOrWhiteSpace(CurrentWsbFilePath) && File.Exists(CurrentWsbFilePath);

    public bool HasUnsavedWsbChanges
    {
        get => _hasUnsavedWsbChanges;
        private set
        {
            if (_hasUnsavedWsbChanges == value) return;
            _hasUnsavedWsbChanges = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentWsbDisplayName));
        }
    }

    public string CurrentWsbDisplayName =>
        string.IsNullOrWhiteSpace(CurrentWsbFilePath)
            ? "Untitled.wsb (unsaved)"
            : HasUnsavedWsbChanges
                ? $"{CurrentWsbFilePath} *"
                : CurrentWsbFilePath;

    public bool IncludeDefaultXmlTags
    {
        get => _includeDefaultXmlTags;
        set
        {
            if (_includeDefaultXmlTags == value) return;
            _includeDefaultXmlTags = value;
            OnPropertyChanged();
            RefreshWsbDerivedState();
        }
    }

    public string XmlPreview
    {
        get => _xmlPreview;
        private set
        {
            if (_xmlPreview == value) return;
            _xmlPreview = value;
            OnPropertyChanged();
        }
    }

    public string StatusMessage
    {
        get => _statusMessage;
        private set
        {
            if (_statusMessage == value) return;
            _statusMessage = value;
            OnPropertyChanged();
        }
    }

    public bool IsElevated
    {
        get => _isElevated;
        private set
        {
            if (_isElevated == value) return;
            _isElevated = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ElevationBadgeText));
        }
    }

    public string ElevationBadgeText => IsElevated
        ? "Administrator (Can Write HKLM Registry)"
        : "Standard User (Read-Only HKLM — Elevate or Export .reg)";

    public WsbReadableSummary WsbSummary
    {
        get => _wsbSummary;
        private set
        {
            _wsbSummary = value;
            OnPropertyChanged();
        }
    }

    public PolicyReadableSummary PolicySummary
    {
        get => _policySummary;
        private set
        {
            _policySummary = value;
            OnPropertyChanged();
        }
    }

    // Dynamic explanations for currently selected WSB setting values
    public string VGpuSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.VGpu, Config.VGpu);
    public string NetworkingSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.Networking, Config.Networking);
    public string ProtectedClientSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.ProtectedClient, Config.ProtectedClient);
    public string AudioInputSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.AudioInput, Config.AudioInput);
    public string VideoInputSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.VideoInput, Config.VideoInput);
    public string PrinterRedirectionSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.PrinterRedirection, Config.PrinterRedirection);
    public string ClipboardRedirectionSelectedExplanation => WsbDocumentationCatalog.DescribeSelection(WsbDocumentationCatalog.ClipboardRedirection, Config.ClipboardRedirection);

    // Commands
    public ICommand NewWsbCommand { get; }
    public ICommand OpenWsbCommand { get; }
    public ICommand SaveWsbCommand { get; }
    public ICommand SaveWsbAsCommand { get; }
    public ICommand CopyXmlCommand { get; }
    public ICommand StartWithOpenWsbFileCommand { get; }
    public ICommand LaunchSandboxCommand { get; }
    public ICommand AddMappedFolderCommand { get; }
    public ICommand RemoveMappedFolderCommand { get; }
    public ICommand BrowseHostFolderCommand { get; }
    public ICommand ApplyPresetDefaultCommand { get; }
    public ICommand ApplyPresetHardenedCommand { get; }
    public ICommand ApplyPresetGlovesOffCommand { get; }
    public ICommand ApplyPresetDevCommand { get; }

    public ICommand RefreshProfilesCommand { get; }
    public ICommand SaveCurrentAsProfileCommand { get; }
    public ICommand LoadProfileCommand { get; }
    public ICommand LaunchProfileCommand { get; }
    public ICommand DuplicateProfileCommand { get; }
    public ICommand DeleteProfileCommand { get; }
    public ICommand OpenProfilesFolderCommand { get; }
    public ICommand RegisterContextMenuCommand { get; }
    public ICommand UnregisterContextMenuCommand { get; }

    public ICommand RefreshRunningSandboxesCommand { get; }
    public ICommand ConnectRunningSandboxCommand { get; }
    public ICommand StopRunningSandboxCommand { get; }
    public ICommand BrowseHotShareFolderCommand { get; }
    public ICommand HotShareFolderCommand { get; }
    public ICommand ExecuteInRunningSandboxCommand { get; }

    public ICommand RefreshPoliciesCommand { get; }
    public ICommand ApplyPoliciesCommand { get; }
    public ICommand ResetPoliciesToNotConfiguredCommand { get; }
    public ICommand BackupLivePoliciesCommand { get; }
    public ICommand ExportRegFileCommand { get; }
    public ICommand ExportPowerShellScriptCommand { get; }
    public ICommand ExportIntuneCsvCommand { get; }
    public ICommand EnableWindowsSandboxFeatureCommand { get; }
    public ICommand RestartAsAdminCommand { get; }

    public void LoadWsbFromPath(string path)
    {
        try
        {
            var xml = File.ReadAllText(path);
            var loaded = WsbSerializer.Deserialize(xml);

            _suppressDirtyTracking = true;
            try
            {
                Config.VGpu = loaded.VGpu;
                Config.Networking = loaded.Networking;
                Config.AudioInput = loaded.AudioInput;
                Config.VideoInput = loaded.VideoInput;
                Config.ProtectedClient = loaded.ProtectedClient;
                Config.PrinterRedirection = loaded.PrinterRedirection;
                Config.ClipboardRedirection = loaded.ClipboardRedirection;
                Config.UseCustomMemory = loaded.UseCustomMemory;
                Config.MemoryInMB = loaded.MemoryInMB;
                Config.LogonCommand = loaded.LogonCommand;
                Config.DisableSmartAppControlInSandbox = loaded.DisableSmartAppControlInSandbox;
                Config.DisableSmartScreenInSandbox = loaded.DisableSmartScreenInSandbox;
                Config.DisableDefenderInSandbox = loaded.DisableDefenderInSandbox;
                Config.ExplorerPowerUserInSandbox = loaded.ExplorerPowerUserInSandbox;

                Config.SmartCardRedirection = loaded.SmartCardRedirection;
                Config.FullScreenMode = loaded.FullScreenMode;
                Config.UseTargetDisplay = loaded.UseTargetDisplay;
                Config.TargetDisplay = loaded.TargetDisplay;
                Config.RdpTransport = loaded.RdpTransport;
                Config.RailMode = loaded.RailMode;
                Config.RebootSupport = loaded.RebootSupport;
                Config.PersistenceSupport = loaded.PersistenceSupport;
                Config.AccountUser = loaded.AccountUser;
                Config.AccountPassword = loaded.AccountPassword;
                Config.UseStorageConfiguration = loaded.UseStorageConfiguration;
                Config.StoragePath = loaded.StoragePath;
                Config.DiskSizeInMB = loaded.DiskSizeInMB;
                Config.DiskEncryption = loaded.DiskEncryption;
                Config.DisplayName = loaded.DisplayName;
                Config.WorkingDirectory = loaded.WorkingDirectory;
                Config.SandboxName = loaded.SandboxName;
                Config.SandboxType = loaded.SandboxType;
                Config.SilentMode = loaded.SilentMode;
                Config.ExitInfoPath = loaded.ExitInfoPath;

                Config.MappedFolders.Clear();
                foreach (var mf in loaded.MappedFolders)
                {
                    Config.MappedFolders.Add(mf);
                }
            }
            finally
            {
                _suppressDirtyTracking = false;
            }

            CurrentWsbFilePath = path;
            HasUnsavedWsbChanges = false;
            RefreshWsbDerivedState();
            StatusMessage = $"Loaded {Path.GetFileName(path)} successfully.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to read .wsb file:\n\n{ex.Message}",
                "KingoftheSandbox — Load Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            StatusMessage = $"Failed to load .wsb file: {ex.Message}";
        }
    }

    private void NewWsb()
    {
        _suppressDirtyTracking = true;
        try
        {
            Config.ResetToDefaults();
        }
        finally
        {
            _suppressDirtyTracking = false;
        }

        CurrentWsbFilePath = null;
        HasUnsavedWsbChanges = false;
        RefreshWsbDerivedState();
        StatusMessage = "Started a new Windows Sandbox configuration with Windows defaults.";
    }

    private void OpenWsb()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Open Windows Sandbox Configuration (.wsb)",
            Filter = "Windows Sandbox Configuration (*.wsb)|*.wsb|XML Files (*.xml)|*.xml|All Files (*.*)|*.*"
        };

        if (dialog.ShowDialog() == true)
        {
            LoadWsbFromPath(dialog.FileName);
        }
    }

    private void SaveWsb()
    {
        if (string.IsNullOrWhiteSpace(CurrentWsbFilePath))
        {
            SaveWsbAs();
            return;
        }

        WriteWsbFile(CurrentWsbFilePath);
    }

    private void SaveWsbAs()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Save Windows Sandbox Configuration (.wsb)",
            Filter = "Windows Sandbox Configuration (*.wsb)|*.wsb|All Files (*.*)|*.*",
            DefaultExt = ".wsb",
            FileName = string.IsNullOrWhiteSpace(CurrentWsbFilePath)
                ? "MySandbox.wsb"
                : Path.GetFileName(CurrentWsbFilePath)
        };

        if (dialog.ShowDialog() == true)
        {
            WriteWsbFile(dialog.FileName);
            CurrentWsbFilePath = dialog.FileName;
        }
    }

    private bool WriteWsbFile(string path)
    {
        try
        {
            var xml = WsbSerializer.Serialize(Config, IncludeDefaultXmlTags);
            File.WriteAllText(path, xml);
            HasUnsavedWsbChanges = false;
            StatusMessage = $"Saved configuration to {path}.";
            return true;
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Could not save .wsb file:\n\n{ex.Message}",
                "KingoftheSandbox — Save Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return false;
        }
    }

    private void CopyXml()
    {
        Clipboard.SetText(XmlPreview);
        StatusMessage = "Copied .wsb XML to clipboard.";
    }

    private void StartWithOpenWsbFile()
    {
        if (!HasOpenWsbFile || string.IsNullOrWhiteSpace(CurrentWsbFilePath))
        {
            MessageBox.Show(
                "No .wsb configuration file is currently open.\n\nOpen an existing .wsb file or save the current configuration first.",
                "KingoftheSandbox — No Open .wsb File",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        var errors = ValidationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            MessageBox.Show(
                "Please resolve the following error(s) before starting Windows Sandbox:\n\n" +
                string.Join("\n", errors.Select(e => $"• {e.Setting}: {e.Message}")),
                "KingoftheSandbox — Configuration Errors",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        if (HasUnsavedWsbChanges)
        {
            var choice = MessageBox.Show(
                $"You have unsaved changes to:\n{CurrentWsbFilePath}\n\n" +
                "Save changes before starting Windows Sandbox?\n" +
                "• Yes: Save changes and start Windows Sandbox with the updated file.\n" +
                "• No: Start Windows Sandbox with the file as currently saved on disk.\n" +
                "• Cancel: Do not start Windows Sandbox.",
                "KingoftheSandbox — Save Before Starting?",
                MessageBoxButton.YesNoCancel,
                MessageBoxImage.Question);

            if (choice == MessageBoxResult.Cancel)
                return;

            if (choice == MessageBoxResult.Yes && !WriteWsbFile(CurrentWsbFilePath))
                return;
        }

        try
        {
            SandboxLauncherService.Launch(CurrentWsbFilePath);
            StatusMessage = $"Started Windows Sandbox with open file: {CurrentWsbFilePath}";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to start Windows Sandbox with '{CurrentWsbFilePath}':\n\n{ex.Message}\n\nMake sure the 'Windows Sandbox' optional feature is enabled.",
                "KingoftheSandbox — Launch Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void LaunchSandbox()
    {
        var errors = ValidationDiagnostics.Where(d => d.Severity == DiagnosticSeverity.Error).ToList();
        if (errors.Count > 0)
        {
            MessageBox.Show(
                "Please resolve the following error(s) before launching Windows Sandbox:\n\n" +
                string.Join("\n", errors.Select(e => $"• {e.Setting}: {e.Message}")),
                "KingoftheSandbox — Configuration Errors",
                MessageBoxButton.OK,
                MessageBoxImage.Warning);
            return;
        }

        try
        {
            string targetPath;
            if (HasOpenWsbFile && !string.IsNullOrWhiteSpace(CurrentWsbFilePath))
            {
                if (!WriteWsbFile(CurrentWsbFilePath)) return;
                targetPath = CurrentWsbFilePath;
            }
            else
            {
                targetPath = Path.Combine(Path.GetTempPath(), $"KingoftheSandbox_{DateTime.Now:yyyyMMdd_HHmmss}.wsb");
                File.WriteAllText(targetPath, XmlPreview);
            }

            SandboxLauncherService.Launch(targetPath);
            StatusMessage = $"Launched Windows Sandbox with {targetPath}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to launch Windows Sandbox:\n\n{ex.Message}\n\nMake sure the 'Windows Sandbox' optional feature is enabled.",
                "KingoftheSandbox — Launch Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private void AddMappedFolder()
    {
        var entry = new MappedFolderEntry { ReadOnly = true };
        Config.MappedFolders.Add(entry);
        StatusMessage = "Added mapped folder entry. Select a host folder path.";
    }

    private void RemoveMappedFolder(object? param)
    {
        if (param is MappedFolderEntry entry)
        {
            Config.MappedFolders.Remove(entry);
            StatusMessage = "Removed mapped folder entry.";
        }
    }

    private void BrowseHostFolder(object? param)
    {
        if (param is not MappedFolderEntry entry) return;

        var dialog = new OpenFolderDialog
        {
            Title = "Select Host Folder to Share into Windows Sandbox"
        };

        if (dialog.ShowDialog() == true)
        {
            entry.HostFolder = dialog.FolderName;
        }
    }

    private void ApplyPresetDefault()
    {
        Config.ResetToDefaults();
        RefreshWsbDerivedState();
        StatusMessage = "Applied 'Windows Default' preset.";
    }

    private void ApplyPresetHardened()
    {
        Config.VGpu = WsbToggleValue.Disable;
        Config.Networking = WsbToggleValue.Disable;
        Config.ProtectedClient = WsbToggleValue.Enable;
        Config.AudioInput = WsbToggleValue.Disable;
        Config.VideoInput = WsbToggleValue.Disable;
        Config.PrinterRedirection = WsbToggleValue.Disable;
        Config.ClipboardRedirection = WsbToggleValue.Disable;
        Config.DisableSmartAppControlInSandbox = false;
        Config.UseCustomMemory = true;
        Config.MemoryInMB = 4096;
        RefreshWsbDerivedState();
        StatusMessage = "Applied 'Hardened / Air-Gapped' preset (no network, no vGPU, Protected Client enabled, all redirections off).";
    }

    private void ApplyPresetGlovesOff()
    {
        Config.VGpu = WsbToggleValue.Disable;
        Config.Networking = WsbToggleValue.Disable;
        Config.ProtectedClient = WsbToggleValue.Enable;
        Config.AudioInput = WsbToggleValue.Disable;
        Config.VideoInput = WsbToggleValue.Disable;
        Config.PrinterRedirection = WsbToggleValue.Disable;
        Config.ClipboardRedirection = WsbToggleValue.Disable;
        Config.DisableSmartAppControlInSandbox = true;
        Config.DisableSmartScreenInSandbox = true;
        Config.DisableDefenderInSandbox = true;
        Config.ExplorerPowerUserInSandbox = true;
        Config.ChainStartupCommands = true;
        Config.UseCustomMemory = true;
        Config.MemoryInMB = 4096;
        RefreshWsbDerivedState();
        StatusMessage = "Applied 'Gloves-Off' preset — isolated Sandbox with SAC, SmartScreen, and Defender Real-Time disabled inside guest.";
    }

    private void ApplyPresetDev()
    {
        Config.VGpu = WsbToggleValue.Enable;
        Config.Networking = WsbToggleValue.Enable;
        Config.ProtectedClient = WsbToggleValue.Disable;
        Config.AudioInput = WsbToggleValue.Disable;
        Config.VideoInput = WsbToggleValue.Disable;
        Config.PrinterRedirection = WsbToggleValue.Disable;
        Config.ClipboardRedirection = WsbToggleValue.Enable;
        Config.UseCustomMemory = true;
        Config.MemoryInMB = 8192;
        RefreshWsbDerivedState();
        StatusMessage = "Applied 'Dev & Testing' preset (8 GB RAM, vGPU, Networking, Clipboard enabled).";
    }

    // =========================================================================
    // TAB 2 — PROFILES & EXPLORER SHORTCUTS
    // =========================================================================

    private void RefreshProfiles()
    {
        SavedProfiles.Clear();
        foreach (var profile in ProfileLibraryService.ListProfiles())
        {
            SavedProfiles.Add(profile);
        }
        IsExplorerContextMenuRegistered = ProfileLibraryService.IsExplorerContextMenuRegistered();
        OnPropertyChanged(nameof(ProfilesSummaryText));
    }

    private void SaveCurrentAsProfile()
    {
        if (string.IsNullOrWhiteSpace(NewProfileName))
        {
            MessageBox.Show(
                "Enter a profile name first (for example: Malware-Testing or Clean-Browser).",
                "KingoftheSandbox — Profile Name Required",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return;
        }

        try
        {
            var xml = WsbSerializer.Serialize(Config, IncludeDefaultXmlTags);
            var savedPath = ProfileLibraryService.SaveProfile(NewProfileName, xml);
            CurrentWsbFilePath = savedPath;
            HasUnsavedWsbChanges = false;
            NewProfileName = string.Empty;
            RefreshProfiles();
            StatusMessage = $"Saved profile to {savedPath}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not save profile:\n\n{ex.Message}", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void LoadProfile(object? param)
    {
        if (param is not SavedProfileInfo profile) return;
        LoadWsbFromPath(profile.FilePath);
        SelectedTabIndex = 0; // Switch to WSB Builder tab
    }

    private void LaunchProfile(object? param)
    {
        if (param is not SavedProfileInfo profile) return;
        try
        {
            SandboxLauncherService.Launch(profile.FilePath);
            StatusMessage = $"Launched Windows Sandbox with profile '{profile.Name}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to launch profile '{profile.Name}':\n\n{ex.Message}", "KingoftheSandbox — Launch Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DuplicateProfile(object? param)
    {
        if (param is not SavedProfileInfo profile) return;
        try
        {
            var copyPath = ProfileLibraryService.DuplicateProfile(profile.FilePath);
            RefreshProfiles();
            StatusMessage = $"Duplicated profile to {Path.GetFileName(copyPath)}.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not duplicate profile:\n\n{ex.Message}", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void DeleteProfile(object? param)
    {
        if (param is not SavedProfileInfo profile) return;
        var confirm = MessageBox.Show(
            $"Delete saved profile '{profile.Name}'?\n\n{profile.FilePath}",
            "KingoftheSandbox — Confirm Delete",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            ProfileLibraryService.DeleteProfile(profile.FilePath);
            RefreshProfiles();
            StatusMessage = $"Deleted profile '{profile.Name}'.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Could not delete profile:\n\n{ex.Message}", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenProfilesFolder()
    {
        try
        {
            var dir = ProfileLibraryService.GetDefaultProfilesDirectory();
            Directory.CreateDirectory(dir);
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            StatusMessage = $"Failed to open profiles folder: {ex.Message}";
        }
    }

    private void RegisterContextMenu()
    {
        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            MessageBox.Show("Could not determine KingoftheSandbox executable path.", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        try
        {
            ProfileLibraryService.RegisterExplorerContextMenu(exePath);
            IsExplorerContextMenuRegistered = true;
            OnPropertyChanged(nameof(ProfilesSummaryText));
            StatusMessage = "Registered 'Edit in KingoftheSandbox' in Windows Explorer right-click menu for .wsb files.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to register context menu:\n\n{ex.Message}", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void UnregisterContextMenu()
    {
        try
        {
            ProfileLibraryService.UnregisterExplorerContextMenu();
            IsExplorerContextMenuRegistered = false;
            OnPropertyChanged(nameof(ProfilesSummaryText));
            StatusMessage = "Removed 'Edit in KingoftheSandbox' from Windows Explorer context menu.";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Failed to remove context menu:\n\n{ex.Message}", "KingoftheSandbox — Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // =========================================================================
    // TAB 3 — LIVE SANDBOXES (wsb.exe)
    // =========================================================================

    private async Task RefreshRunningSandboxesAsync()
    {
        if (!IsWsbCliAvailable) return;
        IsLiveSandboxBusy = true;
        try
        {
            var previousId = SelectedRunningSandbox?.Id;
            var items = await WsbCliService.ListRunningSandboxesAsync();

            RunningSandboxes.Clear();
            foreach (var item in items)
            {
                RunningSandboxes.Add(item);
            }

            SelectedRunningSandbox = RunningSandboxes.FirstOrDefault(s => s.Id == previousId)
                ?? RunningSandboxes.FirstOrDefault();

            OnPropertyChanged(nameof(LiveSandboxSummaryText));
            StatusMessage = $"Found {RunningSandboxes.Count} running Windows Sandbox instance(s).";
        }
        catch (Exception ex)
        {
            StatusMessage = $"wsb list failed: {ex.Message}";
        }
        finally
        {
            IsLiveSandboxBusy = false;
        }
    }

    private async Task ConnectRunningSandboxAsync()
    {
        if (SelectedRunningSandbox is null) return;
        IsLiveSandboxBusy = true;
        try
        {
            var res = await WsbCliService.ConnectAsync(SelectedRunningSandbox.Id);
            StatusMessage = res.Succeeded
                ? $"Reconnected to Sandbox {SelectedRunningSandbox.Id}."
                : $"wsb connect returned exit code {res.ExitCode}: {res.CombinedOutput}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Connect failed: {ex.Message}";
        }
        finally
        {
            IsLiveSandboxBusy = false;
        }
    }

    private async Task StopRunningSandboxAsync()
    {
        if (SelectedRunningSandbox is null) return;
        var id = SelectedRunningSandbox.Id;
        var confirm = MessageBox.Show(
            $"Terminate running Windows Sandbox instance:\n{id}?\n\nAll unsaved state inside that sandbox will be discarded.",
            "KingoftheSandbox — Confirm Stop Sandbox",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        IsLiveSandboxBusy = true;
        try
        {
            var res = await WsbCliService.StopAsync(id);
            StatusMessage = res.Succeeded
                ? $"Stopped Windows Sandbox {id}."
                : $"wsb stop returned exit code {res.ExitCode}: {res.CombinedOutput}";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Stop failed: {ex.Message}";
        }
        finally
        {
            IsLiveSandboxBusy = false;
        }

        await RefreshRunningSandboxesAsync();
    }

    private void BrowseHotShareFolder()
    {
        var dialog = new OpenFolderDialog
        {
            Title = "Select Host Folder to Hot-Share into Running Sandbox"
        };
        if (dialog.ShowDialog() == true)
        {
            HotShareHostPath = dialog.FolderName;
        }
    }

    private async Task HotShareFolderAsync()
    {
        if (SelectedRunningSandbox is null || string.IsNullOrWhiteSpace(HotShareHostPath)) return;
        IsLiveSandboxBusy = true;
        try
        {
            var res = await WsbCliService.ShareFolderAsync(
                SelectedRunningSandbox.Id,
                HotShareHostPath.Trim(),
                HotShareSandboxPath,
                HotShareAllowWrite);

            LiveExecOutput = res.Succeeded
                ? $"[ShareFolder OK] Shared '{HotShareHostPath}' ({(HotShareAllowWrite ? "Read/Write" : "Read-Only")}) into {SelectedRunningSandbox.Id}.\n{res.CombinedOutput}"
                : $"[ShareFolder Exit {res.ExitCode}]\n{res.CombinedOutput}";
            StatusMessage = res.Succeeded
                ? $"Shared folder into running Sandbox {SelectedRunningSandbox.Id}."
                : $"wsb share failed (exit {res.ExitCode}).";
        }
        catch (Exception ex)
        {
            LiveExecOutput = $"[ShareFolder Error]\n{ex.Message}";
            StatusMessage = $"Share failed: {ex.Message}";
        }
        finally
        {
            IsLiveSandboxBusy = false;
        }
    }

    private async Task ExecuteInRunningSandboxAsync()
    {
        if (SelectedRunningSandbox is null || string.IsNullOrWhiteSpace(LiveExecCommandText)) return;
        IsLiveSandboxBusy = true;
        try
        {
            var res = await WsbCliService.ExecuteCommandAsync(
                SelectedRunningSandbox.Id,
                LiveExecCommandText.Trim(),
                LiveExecRunAs,
                LiveExecWorkingDir);

            LiveExecOutput = $"[wsb exec ({LiveExecRunAs}) — Exit Code {res.ExitCode}]\n{res.CombinedOutput}";
            StatusMessage = res.Succeeded
                ? $"Executed command in Sandbox {SelectedRunningSandbox.Id}."
                : $"wsb exec exited with code {res.ExitCode}.";
        }
        catch (Exception ex)
        {
            LiveExecOutput = $"[wsb exec Error]\n{ex.Message}";
            StatusMessage = $"Execute failed: {ex.Message}";
        }
        finally
        {
            IsLiveSandboxBusy = false;
        }
    }

    // =========================================================================
    // TAB 4 — LOCAL POLICIES, BACKUP, EXPORTS & HOST READINESS
    // =========================================================================

    private void BackupLivePolicies()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Backup Current Live HKLM Policies (.reg)",
            Filter = "Registry Backup (*.reg)|*.reg|All Files (*.*)|*.*",
            DefaultExt = ".reg",
            FileName = $"WindowsSandboxPolicies_Backup_{DateTime.Now:yyyyMMdd_HHmmss}.reg"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var content = SandboxPolicyService.GenerateLiveBackupRegFileContent(Policies, InternalRegistrySettings);
                File.WriteAllText(dialog.FileName, content);
                StatusMessage = $"Backed up live HKLM policy state to {dialog.FileName}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Backup failed:\n\n{ex.Message}", "KingoftheSandbox — Backup Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ExportPowerShellScript()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export PowerShell Deployment Script (.ps1)",
            Filter = "PowerShell Script (*.ps1)|*.ps1|All Files (*.*)|*.*",
            DefaultExt = ".ps1",
            FileName = "Apply-WindowsSandboxPolicies.ps1"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var content = SandboxPolicyService.GeneratePowerShellDeploymentScript(Policies, InternalRegistrySettings);
                File.WriteAllText(dialog.FileName, content);
                StatusMessage = $"Exported PowerShell deployment script to {dialog.FileName}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed:\n\n{ex.Message}", "KingoftheSandbox — Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void ExportIntuneCsv()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Intune OMA-URI Reference Table (.csv)",
            Filter = "CSV File (*.csv)|*.csv|All Files (*.*)|*.*",
            DefaultExt = ".csv",
            FileName = "WindowsSandbox_Intune_OMA_URI.csv"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var content = SandboxPolicyService.GenerateIntuneOmaUriCsv(Policies);
                File.WriteAllText(dialog.FileName, content);
                StatusMessage = $"Exported Intune OMA-URI CSV to {dialog.FileName}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Export failed:\n\n{ex.Message}", "KingoftheSandbox — Export Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }

    private void EnableWindowsSandboxFeature()
    {
        var confirm = MessageBox.Show(
            "This will launch an elevated PowerShell window running:\n\n" +
            "Enable-WindowsOptionalFeature -Online -FeatureName Containers-DisposableClientVM -All\n\n" +
            "A reboot may be required after installation. Continue?",
            "KingoftheSandbox — Enable Windows Sandbox Feature",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        if (SandboxPolicyService.TryEnableWindowsSandboxFeatureElevated())
        {
            StatusMessage = "Launched elevated PowerShell to enable Windows Sandbox feature.";
        }
        else
        {
            StatusMessage = "UAC elevation was cancelled.";
        }
    }

    private void RefreshPolicies()
    {
        try
        {
            SandboxPolicyService.RefreshFromRegistry(Policies, syncDesiredToLive: true);
            SandboxPolicyService.RefreshInternalFromRegistry(InternalRegistrySettings, syncDesiredToLive: true);

            RelatedHostDiagnostics.Clear();
            foreach (var diag in SandboxPolicyService.ReadRelatedHostDiagnostics())
            {
                RelatedHostDiagnostics.Add(diag);
            }

            PolicySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);
            RefreshWsbDerivedState();
            StatusMessage = "Refreshed live Windows Sandbox policies and internal settings from HKLM Registry.";
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error reading Registry policies: {ex.Message}";
        }
    }

    private void ApplyPolicies()
    {
        if (!IsElevated)
        {
            var choice = MessageBox.Show(
                "Writing to HKEY_LOCAL_MACHINE requires Administrator privileges.\n\n" +
                "Would you like to restart KingoftheSandbox as Administrator now?\n(Click 'No' if you prefer to use 'Export .reg File' instead.)",
                "KingoftheSandbox — Administrator Required",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information);

            if (choice == MessageBoxResult.Yes)
            {
                RestartAsAdmin();
            }
            return;
        }

        try
        {
            SandboxPolicyService.ApplyToRegistry(Policies);
            SandboxPolicyService.ApplyInternalToRegistry(InternalRegistrySettings);
            PolicySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);
            RefreshWsbDerivedState();
            StatusMessage = "Applied policy & internal registry changes to HKLM. Restart Windows Sandbox for changes to take effect.";
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Failed to write Registry policies:\n\n{ex.Message}",
                "KingoftheSandbox — Registry Write Error",
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            StatusMessage = $"Registry write failed: {ex.Message}";
        }
    }

    private void ResetPoliciesToNotConfigured()
    {
        foreach (var policy in Policies)
        {
            policy.DesiredState = PolicyState.NotConfigured;
        }
        foreach (var setting in InternalRegistrySettings)
        {
            setting.DesiredDWordState = PolicyState.NotConfigured;
            setting.DesiredStringValue = string.Empty;
        }
        SandboxPolicyService.UpdateDependencyWarnings(Policies);
        PolicySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);
        StatusMessage = "Set all desired policies and internal registry settings to 'Not Configured'. Click 'Apply Changes to Registry' to commit.";
    }

    private void ExportRegFile()
    {
        var dialog = new SaveFileDialog
        {
            Title = "Export Windows Sandbox Policies (.reg)",
            Filter = "Registry File (*.reg)|*.reg|All Files (*.*)|*.*",
            DefaultExt = ".reg",
            FileName = "WindowsSandboxPolicies.reg"
        };

        if (dialog.ShowDialog() == true)
        {
            try
            {
                var content = SandboxPolicyService.GenerateRegFileContent(Policies, InternalRegistrySettings);
                File.WriteAllText(dialog.FileName, content);
                StatusMessage = $"Exported Registry policy file to {dialog.FileName}.";
            }
            catch (Exception ex)
            {
                MessageBox.Show(
                    $"Failed to export .reg file:\n\n{ex.Message}",
                    "KingoftheSandbox — Export Error",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
            }
        }
    }

    private void RestartAsAdmin()
    {
        if (SandboxPolicyService.TryRestartElevated())
        {
            Application.Current.Shutdown();
        }
        else
        {
            StatusMessage = "UAC elevation was cancelled.";
        }
    }

    private void OnConfigChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_suppressDirtyTracking)
            HasUnsavedWsbChanges = true;
        RefreshWsbDerivedState();
        OnPropertyChanged(nameof(VGpuSelectedExplanation));
        OnPropertyChanged(nameof(NetworkingSelectedExplanation));
        OnPropertyChanged(nameof(ProtectedClientSelectedExplanation));
        OnPropertyChanged(nameof(AudioInputSelectedExplanation));
        OnPropertyChanged(nameof(VideoInputSelectedExplanation));
        OnPropertyChanged(nameof(PrinterRedirectionSelectedExplanation));
        OnPropertyChanged(nameof(ClipboardRedirectionSelectedExplanation));
    }

    private void OnMappedFoldersChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (MappedFolderEntry item in e.OldItems)
                item.PropertyChanged -= OnMappedFolderItemChanged;
        }
        if (e.NewItems is not null)
        {
            foreach (MappedFolderEntry item in e.NewItems)
                item.PropertyChanged += OnMappedFolderItemChanged;
        }
        if (!_suppressDirtyTracking)
            HasUnsavedWsbChanges = true;
        RefreshWsbDerivedState();
    }

    private void OnMappedFolderItemChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!_suppressDirtyTracking)
            HasUnsavedWsbChanges = true;
        RefreshWsbDerivedState();
    }

    private void OnPolicyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(SandboxPolicyItem.DesiredState) or nameof(SandboxPolicyItem.LiveState))
        {
            SandboxPolicyService.UpdateDependencyWarnings(Policies);
            PolicySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);
        }
    }

    private void OnInternalSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(InternalRegistrySetting.DesiredDWordState)
            or nameof(InternalRegistrySetting.DesiredStringValue)
            or nameof(InternalRegistrySetting.LiveDWordState)
            or nameof(InternalRegistrySetting.LiveStringValue)
            or nameof(InternalRegistrySetting.LiveStringExists))
        {
            PolicySummary = SandboxPolicyService.BuildReadableSummary(Policies, InternalRegistrySettings);
        }
    }

    private void RefreshWsbDerivedState()
    {
        XmlPreview = WsbSerializer.Serialize(Config, IncludeDefaultXmlTags);
        WsbSummary = WsbSerializer.BuildReadableSummary(Config);

        ValidationDiagnostics.Clear();
        foreach (var diag in WsbSerializer.Validate(Config, Policies, HostTotalMemoryMB))
        {
            ValidationDiagnostics.Add(diag);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
