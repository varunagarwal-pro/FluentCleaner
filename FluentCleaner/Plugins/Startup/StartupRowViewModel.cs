using FluentCleaner.Models;

namespace FluentCleaner.Plugins.Startup;

public sealed class StartupRowViewModel
{
    public StartupRowViewModel(StartupEntry entry)
    {
        Entry = entry;
    }

    public StartupEntry Entry { get; }

    public string Name => Entry.Name;
    public string Command => Entry.Command;
    public string TargetPath => Entry.TargetPath;
    public string Publisher => string.IsNullOrWhiteSpace(Entry.Publisher) ? "—" : Entry.Publisher;
    public string Description => Entry.Description;
    public string Location => Entry.Location;
    public string Architecture => Entry.Architecture;
    public bool FileExists => Entry.FileExists;
    public bool CanOpenLocation => Entry.FileExists && !string.IsNullOrWhiteSpace(Entry.TargetPath);
    public bool CanOpenRegedit => !string.IsNullOrWhiteSpace(Entry.RegistryKeyPath);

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

    public string StateLabel => Entry.State switch
    {
        StartupState.Enabled  => Entry.FileExists ? "Enabled" : "Missing File",
        StartupState.Disabled => "Disabled",
        _                     => "Unknown"
    };

    public string ScopeLabel => Entry.Scope switch
    {
        StartupScope.CurrentUser => "User",
        StartupScope.AllUsers    => "Machine",
        _                        => "System"
    };

    public string DetailOrLocation => string.IsNullOrWhiteSpace(Entry.Detail)
        ? Entry.Location
        : $"{Entry.Location} · {Entry.Detail}";
}
