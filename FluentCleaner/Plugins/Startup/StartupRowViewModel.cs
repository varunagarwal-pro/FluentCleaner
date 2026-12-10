using CommunityToolkit.Mvvm.ComponentModel;
using FluentCleaner.Models;

namespace FluentCleaner.Plugins.Startup;

public sealed class StartupRowViewModel : ObservableObject
{
    private StartupEntry _entry;
    private bool _isToggling;

    public StartupRowViewModel(StartupEntry entry)
    {
        _entry = entry;
    }

    public StartupEntry Entry
    {
        get => _entry;
        private set
        {
            if (SetProperty(ref _entry, value))
            {
                OnPropertyChanged(nameof(State));
                OnPropertyChanged(nameof(IsEnabled));
                OnPropertyChanged(nameof(StateLabel));
                OnPropertyChanged(nameof(StatusBadgeBgHex));
                OnPropertyChanged(nameof(StatusBadgeFgHex));
                OnPropertyChanged(nameof(StatusDotGlyph));
                OnPropertyChanged(nameof(ToggleActionLabel));
            }
        }
    }

    public bool IsToggling
    {
        get => _isToggling;
        set
        {
            if (SetProperty(ref _isToggling, value))
                OnPropertyChanged(nameof(CanToggleNow));
        }
    }

    public void UpdateState(StartupState newState) => Entry = Entry.WithState(newState);

    public string Name => Entry.Name;
    public string Command => Entry.Command;
    public string TargetPath => Entry.TargetPath;
    public string TargetPathDisplay => string.IsNullOrWhiteSpace(Entry.TargetPath) ? "—" : Entry.TargetPath;
    public string Publisher => string.IsNullOrWhiteSpace(Entry.Publisher) ? "Unknown Publisher" : Entry.Publisher;
    public string Description => string.IsNullOrWhiteSpace(Entry.Description) ? "No file description available." : Entry.Description;
    public string Location => Entry.Location;
    public string Architecture => Entry.Architecture;
    public StartupState State => Entry.State;
    public bool FileExists => Entry.FileExists;
    public bool CanToggle => Entry.CanToggle;
    public bool IsProtectedReadOnly => !Entry.CanToggle;
    public bool CanToggleNow => Entry.CanToggle && !IsToggling;
    public bool IsEnabled => Entry.State == StartupState.Enabled;
    public bool CanOpenLocation => Entry.FileExists && !string.IsNullOrWhiteSpace(Entry.TargetPath);
    public bool CanOpenRegedit => !string.IsNullOrWhiteSpace(Entry.RegistryKeyPath);

    public bool IsMicrosoft =>
        Entry.Publisher.Contains("Microsoft", StringComparison.OrdinalIgnoreCase) ||
        Entry.Name.StartsWith("Active Setup:", StringComparison.OrdinalIgnoreCase) ||
        Entry.TargetPath.StartsWith(@"C:\Windows\", StringComparison.OrdinalIgnoreCase);

    public string ToggleActionLabel => IsEnabled ? "Disable" : "Enable";

    public string CategoryLabel => Entry.Category switch
    {
        StartupCategory.Logon            => "Logon / Run",
        StartupCategory.StartupFolder    => "Startup Folder",
        StartupCategory.StoreApp         => "Store App",
        StartupCategory.ScheduledTask    => "Scheduled Task",
        StartupCategory.Service          => "Service",
        StartupCategory.Driver           => "Driver",
        StartupCategory.Winlogon         => "Winlogon / AppInit",
        StartupCategory.ExplorerHook     => "Explorer / BHO",
        StartupCategory.BootExecute      => "Boot Execute",
        StartupCategory.LsaAndNetwork    => "LSA / Print",
        StartupCategory.ImageHijack      => "IFEO Hijack",
        StartupCategory.CommandProcessor => "Cmd AutoRun",
        _                                => Entry.Category.ToString()
    };

    public string CategoryIconGlyph => Entry.Category switch
    {
        StartupCategory.Logon            => "\uE7E8",
        StartupCategory.StartupFolder    => "\uE8B7",
        StartupCategory.StoreApp         => "\uE719",
        StartupCategory.ScheduledTask    => "\uE823",
        StartupCategory.Service          => "\uE90F",
        StartupCategory.Driver           => "\uE964",
        StartupCategory.Winlogon         => "\uE72E",
        StartupCategory.ExplorerHook     => "\uE774",
        StartupCategory.BootExecute      => "\uE7F4",
        StartupCategory.LsaAndNetwork    => "\uE83D",
        StartupCategory.ImageHijack      => "\uE7BA",
        StartupCategory.CommandProcessor => "\uE756",
        _                                => "\uE7E8"
    };

    public string CategoryAccentHex => Entry.Category switch
    {
        StartupCategory.Logon            => "#38BDF8",
        StartupCategory.StartupFolder    => "#2DD4BF",
        StartupCategory.StoreApp         => "#A78BFA",
        StartupCategory.ScheduledTask    => "#818CF8",
        StartupCategory.Service          => "#F59E0B",
        StartupCategory.Driver           => "#FB7185",
        StartupCategory.Winlogon         => "#F87171",
        StartupCategory.ExplorerHook     => "#FB923C",
        StartupCategory.BootExecute      => "#EF4444",
        StartupCategory.LsaAndNetwork    => "#E879F9",
        StartupCategory.ImageHijack      => "#EF4444",
        StartupCategory.CommandProcessor => "#F43F5E",
        _                                => "#38BDF8"
    };

    public string CategoryTintHex => Entry.Category switch
    {
        StartupCategory.Logon            => "#2238BDF8",
        StartupCategory.StartupFolder    => "#222DD4BF",
        StartupCategory.StoreApp         => "#22A78BFA",
        StartupCategory.ScheduledTask    => "#22818CF8",
        StartupCategory.Service          => "#22F59E0B",
        StartupCategory.Driver           => "#22FB7185",
        StartupCategory.Winlogon         => "#22F87171",
        StartupCategory.ExplorerHook     => "#22FB923C",
        StartupCategory.BootExecute      => "#22EF4444",
        StartupCategory.LsaAndNetwork    => "#22E879F9",
        StartupCategory.ImageHijack      => "#22EF4444",
        StartupCategory.CommandProcessor => "#22F43F5E",
        _                                => "#2238BDF8"
    };

    public string StateLabel => Entry.State switch
    {
        StartupState.Enabled  => Entry.FileExists ? "Enabled" : "Missing File",
        StartupState.Disabled => "Disabled",
        _                     => "Unknown"
    };

    public string StatusDotGlyph => Entry.State switch
    {
        StartupState.Enabled when Entry.FileExists => "\uE73E",
        StartupState.Enabled                       => "\uE7BA",
        StartupState.Disabled                      => "\uE711",
        _                                          => "\uE9CE"
    };

    public string StatusBadgeBgHex => Entry.State switch
    {
        StartupState.Enabled when Entry.FileExists => "#2210B981",
        StartupState.Enabled                       => "#26F59E0B",
        StartupState.Disabled                      => "#2464748B",
        _                                          => "#2464748B"
    };

    public string StatusBadgeFgHex => Entry.State switch
    {
        StartupState.Enabled when Entry.FileExists => "#34D399",
        StartupState.Enabled                       => "#FBBF24",
        StartupState.Disabled                      => "#94A3B8",
        _                                          => "#94A3B8"
    };

    public string ScopeLabel => Entry.Scope switch
    {
        StartupScope.CurrentUser => "User",
        StartupScope.AllUsers    => "Machine",
        _                        => "System"
    };

    public string ScopeBadgeBgHex => Entry.Scope switch
    {
        StartupScope.CurrentUser => "#2238BDF8",
        StartupScope.AllUsers    => "#22A78BFA",
        _                        => "#22F59E0B"
    };

    public string DetailOrLocation => string.IsNullOrWhiteSpace(Entry.Detail)
        ? Entry.Location
        : $"{Entry.Location} · {Entry.Detail}";
}
