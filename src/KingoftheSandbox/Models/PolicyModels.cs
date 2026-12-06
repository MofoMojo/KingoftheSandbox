using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace KingoftheSandbox.Models;

public enum PolicyState
{
    NotConfigured,
    Enabled,
    Disabled
}

public sealed class SandboxPolicyItem : INotifyPropertyChanged
{
    private PolicyState _liveState = PolicyState.NotConfigured;
    private int? _liveRawValue;
    private PolicyState _desiredState = PolicyState.NotConfigured;
    private bool _dependencyWarningActive;

    public required string PolicyName { get; init; }
    public required string FriendlyName { get; init; }
    public required string RegistryKeyPath { get; init; }
    public required string RegistryValueName { get; init; }
    public required string OmaUri { get; init; }
    public required string GroupPolicyPath { get; init; }
    public required string AdmxFileName { get; init; }
    public required string ApplicableOs { get; init; }
    public required string SupportedEditions { get; init; }
    public required bool DefaultWhenNotConfiguredIsEnabled { get; init; }
    public required string Summary { get; init; }
    public required string EnabledExplanation { get; init; }
    public required string DisabledExplanation { get; init; }
    public required string NotConfiguredExplanation { get; init; }
    public string? SecurityNote { get; init; }
    public string? DependencyNote { get; init; }
    public string? DependsOnPolicyName { get; init; }
    public bool RestartRequired { get; init; } = true;

    public PolicyState LiveState
    {
        get => _liveState;
        set
        {
            if (_liveState == value) return;
            _liveState = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveStateLabel));
            OnPropertyChanged(nameof(HasPendingChange));
            OnPropertyChanged(nameof(EffectiveLiveIsEnabled));
        }
    }

    public int? LiveRawValue
    {
        get => _liveRawValue;
        set
        {
            if (_liveRawValue == value) return;
            _liveRawValue = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveStateLabel));
        }
    }

    public PolicyState DesiredState
    {
        get => _desiredState;
        set
        {
            if (_desiredState == value) return;
            _desiredState = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPendingChange));
            OnPropertyChanged(nameof(SelectedStateExplanation));
            OnPropertyChanged(nameof(DesiredStateLabel));
        }
    }

    public bool DependencyWarningActive
    {
        get => _dependencyWarningActive;
        set
        {
            if (_dependencyWarningActive == value) return;
            _dependencyWarningActive = value;
            OnPropertyChanged();
        }
    }

    public bool HasPendingChange => LiveState != DesiredState;

    public bool EffectiveLiveIsEnabled => LiveState switch
    {
        PolicyState.Enabled => true,
        PolicyState.Disabled => false,
        _ => DefaultWhenNotConfiguredIsEnabled
    };

    public string LiveStateLabel => LiveState switch
    {
        PolicyState.Enabled => "Live: Enabled (REG_DWORD = 1)",
        PolicyState.Disabled => "Live: Disabled (REG_DWORD = 0)",
        _ => LiveRawValue.HasValue
            ? $"Live: Custom DWORD ({LiveRawValue.Value})"
            : "Live: Not Configured (Absent)"
    };

    public string DesiredStateLabel => DesiredState switch
    {
        PolicyState.Enabled => "Enabled (1)",
        PolicyState.Disabled => "Disabled (0)",
        _ => "Not Configured (Delete Value)"
    };

    public string SelectedStateExplanation => DesiredState switch
    {
        PolicyState.Enabled => EnabledExplanation,
        PolicyState.Disabled => DisabledExplanation,
        _ => NotConfiguredExplanation
    };

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

public sealed record RelatedHostDiagnostic(
    string Name,
    string SourcePath,
    string CurrentValue,
    string Impact,
    bool IsRestrictiveOrMissing);

public enum InternalRegValueKind
{
    DWordToggle,
    StringValue
}

public sealed class InternalRegistrySetting : INotifyPropertyChanged
{
    private PolicyState _liveDWordState = PolicyState.NotConfigured;
    private PolicyState _desiredDWordState = PolicyState.NotConfigured;
    private string _liveStringValue = string.Empty;
    private string _desiredStringValue = string.Empty;
    private bool _liveStringExists;

    public required string Id { get; init; }
    public required string FriendlyName { get; init; }
    public required string RegistrySubKey { get; init; }
    public string FullRegistryKeyPath => @"HKEY_LOCAL_MACHINE\" + RegistrySubKey;
    public required string RegistryValueName { get; init; }
    public required InternalRegValueKind ValueKind { get; init; }
    public required string Summary { get; init; }
    public required string EnabledOrSetExplanation { get; init; }
    public required string DisabledOrEmptyExplanation { get; init; }
    public string? DefaultHint { get; init; }

    public bool IsDWordToggle => ValueKind == InternalRegValueKind.DWordToggle;
    public bool IsStringValue => ValueKind == InternalRegValueKind.StringValue;

    public PolicyState LiveDWordState
    {
        get => _liveDWordState;
        set
        {
            if (_liveDWordState == value) return;
            _liveDWordState = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveBadgeText));
            OnPropertyChanged(nameof(HasPendingChange));
            OnPropertyChanged(nameof(LiveBadgeState));
        }
    }

    public PolicyState DesiredDWordState
    {
        get => _desiredDWordState;
        set
        {
            if (_desiredDWordState == value) return;
            _desiredDWordState = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPendingChange));
        }
    }

    public string LiveStringValue
    {
        get => _liveStringValue;
        set
        {
            if (_liveStringValue == value) return;
            _liveStringValue = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveBadgeText));
            OnPropertyChanged(nameof(HasPendingChange));
        }
    }

    public bool LiveStringExists
    {
        get => _liveStringExists;
        set
        {
            if (_liveStringExists == value) return;
            _liveStringExists = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(LiveBadgeText));
            OnPropertyChanged(nameof(LiveBadgeState));
            OnPropertyChanged(nameof(HasPendingChange));
        }
    }

    public string DesiredStringValue
    {
        get => _desiredStringValue;
        set
        {
            if (_desiredStringValue == value) return;
            _desiredStringValue = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasPendingChange));
        }
    }

    public PolicyState LiveBadgeState => IsDWordToggle
        ? LiveDWordState
        : LiveStringExists ? PolicyState.Enabled : PolicyState.NotConfigured;

    public string LiveBadgeText => IsDWordToggle
        ? LiveDWordState switch
        {
            PolicyState.Enabled => "Live: Enabled (REG_DWORD = 1)",
            PolicyState.Disabled => "Live: Disabled (REG_DWORD = 0)",
            _ => "Live: Not Configured (Absent)"
        }
        : LiveStringExists
            ? $"Live: \"{LiveStringValue}\""
            : "Live: Not Configured (Absent)";

    public bool HasPendingChange => IsDWordToggle
        ? LiveDWordState != DesiredDWordState
        : (LiveStringExists ? LiveStringValue : string.Empty) != (DesiredStringValue?.Trim() ?? string.Empty);

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}
