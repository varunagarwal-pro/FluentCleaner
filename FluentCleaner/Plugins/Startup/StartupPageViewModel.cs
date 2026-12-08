using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentCleaner.Models;
using FluentCleaner.Services;

namespace FluentCleaner.Plugins.Startup;

public sealed class StartupPageViewModel : ObservableObject
{
    private List<StartupRowViewModel> _allRows = new();
    private bool _isBusy;
    private string _searchQuery = string.Empty;
    private string _categoryFilter = "All";
    private string _statusText = "Ready to scan Windows startup entries.";
    private StartupRowViewModel? _selectedRow;
    private long _lastScanMs;

    public ObservableCollection<StartupRowViewModel> Rows { get; } = new();

    public string[] CategoryFilters { get; } =
    [
        "All",
        "Logon & Folders",
        "Store Apps",
        "Scheduled Tasks",
        "Services",
        "Drivers",
        "Winlogon & Hidden",
        "Disabled",
        "Missing File"
    ];

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (SetProperty(ref _isBusy, value))
                OnPropertyChanged(nameof(IsNotBusy));
        }
    }

    public bool IsNotBusy => !IsBusy;

    public string SearchQuery
    {
        get => _searchQuery;
        set
        {
            if (SetProperty(ref _searchQuery, value))
                ApplyFilter();
        }
    }

    public string CategoryFilter
    {
        get => _categoryFilter;
        set
        {
            if (SetProperty(ref _categoryFilter, value))
                ApplyFilter();
        }
    }

    public string StatusText
    {
        get => _statusText;
        set => SetProperty(ref _statusText, value);
    }

    public StartupRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set => SetProperty(ref _selectedRow, value);
    }

    public async Task ScanAsync()
    {
        if (IsBusy) return;
        IsBusy = true;
        StatusText = "Scanning Registry, Startup folders, Store apps, Scheduled Tasks, Services, Drivers, and Winlogon hooks...";

        try
        {
            var sw = Stopwatch.StartNew();
            var entries = await StartupScannerService.ScanAsync();
            sw.Stop();
            _lastScanMs = sw.ElapsedMilliseconds;
            _allRows = entries.Select(e => new StartupRowViewModel(e)).ToList();
            ApplyFilter();
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyFilter()
    {
        IEnumerable<StartupRowViewModel> filtered = _allRows;

        filtered = CategoryFilter switch
        {
            "Logon & Folders" => filtered.Where(r => r.Entry.Category is StartupCategory.Logon or StartupCategory.StartupFolder),
            "Store Apps" => filtered.Where(r => r.Entry.Category == StartupCategory.StoreApp),
            "Scheduled Tasks" => filtered.Where(r => r.Entry.Category == StartupCategory.ScheduledTask),
            "Services" => filtered.Where(r => r.Entry.Category == StartupCategory.Service),
            "Drivers" => filtered.Where(r => r.Entry.Category == StartupCategory.Driver),
            "Winlogon & Hidden" => filtered.Where(r => r.Entry.Category is StartupCategory.Winlogon or StartupCategory.ExplorerHook or StartupCategory.BootExecute or StartupCategory.LsaAndNetwork or StartupCategory.ImageHijack or StartupCategory.CommandProcessor),
            "Disabled" => filtered.Where(r => r.Entry.State == StartupState.Disabled),
            "Missing File" => filtered.Where(r => !r.Entry.FileExists),
            _ => filtered
        };

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            string q = SearchQuery.Trim();
            filtered = filtered.Where(r =>
                r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Command.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Location.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.CategoryLabel.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        var list = filtered.ToList();
        Rows.Clear();
        foreach (var item in list)
            Rows.Add(item);

        int missing = list.Count(r => !r.Entry.FileExists);
        int disabled = list.Count(r => r.Entry.State == StartupState.Disabled);
        StatusText = $"{list.Count} of {_allRows.Count} startup entries shown · {disabled} disabled · {missing} missing file · {_lastScanMs} ms";
    }
}
