namespace FluentCleaner.Models;

public enum StartupCategory
{
    Logon,
    StartupFolder,
    StoreApp,
    ScheduledTask,
    Service,
    Driver,
    Winlogon,
    ExplorerHook,
    BootExecute,
    LsaAndNetwork,
    ImageHijack,
    CommandProcessor
}

public enum StartupState
{
    Enabled,
    Disabled,
    Unknown
}

public enum StartupScope
{
    CurrentUser,
    AllUsers,
    System
}

public sealed class StartupEntry
{
    public StartupEntry(
        string Id,
        string Name,
        string Command,
        string TargetPath,
        string Publisher,
        string Description,
        string Location,
        string? RegistryKeyPath,
        StartupCategory Category,
        StartupScope Scope,
        string Architecture,
        StartupState State,
        bool FileExists,
        string? Detail = null)
    {
        this.Id = Id;
        this.Name = Name;
        this.Command = Command;
        this.TargetPath = TargetPath;
        this.Publisher = Publisher;
        this.Description = Description;
        this.Location = Location;
        this.RegistryKeyPath = RegistryKeyPath;
        this.Category = Category;
        this.Scope = Scope;
        this.Architecture = Architecture;
        this.State = State;
        this.FileExists = FileExists;
        this.Detail = Detail;
    }

    public string Id { get; }
    public string Name { get; }
    public string Command { get; }
    public string TargetPath { get; }
    public string Publisher { get; }
    public string Description { get; }
    public string Location { get; }
    public string? RegistryKeyPath { get; }
    public StartupCategory Category { get; }
    public StartupScope Scope { get; }
    public string Architecture { get; }
    public StartupState State { get; }
    public bool FileExists { get; }
    public string? Detail { get; }
}
