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
    private string? _currentWsbFilePath;
    private bool _hasUnsavedWsbChanges;
    private bool _suppressDirtyTracking;
    private bool _includeDefaultXmlTags;
    private string _xmlPreview = string.Empty;
    private string _statusMessage = "Ready.";
    private WsbReadableSummary _wsbSummary;
    private PolicyReadableSummary _policySummary;
    private bool _isElevated;

    public MainViewModel()
    {
        IsElevated = SandboxPolicyService.IsRunningAsAdministrator();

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

        // Commands — WSB Tab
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
        ApplyPresetDevCommand = new RelayCommand(ApplyPresetDev);

        // Commands — Local Policy Tab
        RefreshPoliciesCommand = new RelayCommand(RefreshPolicies);
        ApplyPoliciesCommand = new RelayCommand(ApplyPolicies);
        ResetPoliciesToNotConfiguredCommand = new RelayCommand(ResetPoliciesToNotConfigured);
        ExportRegFileCommand = new RelayCommand(ExportRegFile);
        RestartAsAdminCommand = new RelayCommand(RestartAsAdmin);

        _wsbSummary = WsbSerializer.BuildReadableSummary(Config);
        _policySummary = SandboxPolicyService.BuildReadableSummary(Policies);

        RefreshPolicies();
        RefreshWsbDerivedState();
    }

    public WsbConfiguration Config { get; }
    public ObservableCollection<SandboxPolicyItem> Policies { get; }
    public ObservableCollection<InternalRegistrySetting> InternalRegistrySettings { get; }
    public ObservableCollection<RelatedHostDiagnostic> RelatedHostDiagnostics { get; }
    public ObservableCollection<ValidationDiagnostic> ValidationDiagnostics { get; }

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
    public ICommand ApplyPresetDevCommand { get; }

    public ICommand RefreshPoliciesCommand { get; }
    public ICommand ApplyPoliciesCommand { get; }
    public ICommand ResetPoliciesToNotConfiguredCommand { get; }
    public ICommand ExportRegFileCommand { get; }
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
        Config.UseCustomMemory = true;
        Config.MemoryInMB = 4096;
        RefreshWsbDerivedState();
        StatusMessage = "Applied 'Hardened / Air-Gapped' preset (no network, no vGPU, Protected Client enabled, all redirections off).";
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
        foreach (var diag in WsbSerializer.Validate(Config, Policies))
        {
            ValidationDiagnostics.Add(diag);
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
