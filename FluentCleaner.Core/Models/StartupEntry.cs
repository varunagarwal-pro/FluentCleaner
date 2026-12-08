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
        string? Detail = null,
        string? RegistryValueName = null,
        bool Is32BitView = false,
        bool CanToggle = false)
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
        this.RegistryValueName = RegistryValueName;
        this.Is32BitView = Is32BitView;
        this.CanToggle = CanToggle;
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
    public string? RegistryValueName { get; }
    public bool Is32BitView { get; }
    public bool CanToggle { get; }

    public StartupEntry WithState(StartupState newState) => new(
        Id, Name, Command, TargetPath, Publisher, Description, Location,
        RegistryKeyPath, Category, Scope, Architecture, newState, FileExists,
        Detail, RegistryValueName, Is32BitView, CanToggle);
}

public sealed class StartupToggleResult
{
    public StartupToggleResult(bool Succeeded, StartupState NewState, string Message, bool RequiresElevation = false)
    {
        this.Succeeded = Succeeded;
        this.NewState = NewState;
        this.Message = Message;
        this.RequiresElevation = RequiresElevation;
    }

    public bool Succeeded { get; }
    public StartupState NewState { get; }
    public string Message { get; }
    public bool RequiresElevation { get; }
}
