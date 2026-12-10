using System.Collections.ObjectModel;
using System.Diagnostics;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentCleaner.Models;
using FluentCleaner.Services;
using Microsoft.UI.Xaml.Controls;

namespace FluentCleaner.Plugins.Startup;

/// <summary>
/// NativeAOT-safe grouped collection inheriting ObservableCollection directly
/// so WinUI 3 CollectionViewSource needs no reflection-based ItemsPath.
/// </summary>
public sealed class StartupGroup : ObservableCollection<StartupRowViewModel>
{
    public StartupGroup(string key, string iconGlyph, string accentHex, IEnumerable<StartupRowViewModel> items)
        : base(items)
    {
        Key = key;
        IconGlyph = iconGlyph;
        AccentHex = accentHex;
    }

    public string Key { get; }
    public string IconGlyph { get; }
    public string AccentHex { get; }
    public string CountBadge => $"{Count} {(Count == 1 ? "item" : "items")}";
}

public sealed class StartupPageViewModel : ObservableObject
{
    private List<StartupRowViewModel> _allRows = new();
    private CancellationTokenSource? _scanCts;
    private bool _isBusy;
    private string _searchQuery = string.Empty;
    private string _categoryFilter = "All";
    private string _tabFilter = "All";
    private string _statusFilter = "All";
    private string _groupBy = "None";
    private bool _hideMicrosoft;
    private string _sortColumn = "Entry";
    private bool _sortAscending = true;
    private string _statusText = "Ready to scan Windows startup entries.";
    private StartupRowViewModel? _selectedRow;
    private long _lastScanMs;

    private int _totalCount;
    private int _enabledCount;
    private int _disabledCount;
    private int _missingFileCount;
    private int _shownCount;

    private bool _bannerOpen;
    private string _bannerTitle = string.Empty;
    private string _bannerMessage = string.Empty;
    private InfoBarSeverity _bannerSeverity = InfoBarSeverity.Informational;

    public ObservableCollection<StartupRowViewModel> Rows { get; } = new();
    public ObservableCollection<StartupGroup> Groups { get; } = new();

    public string[] CategoryFilters { get; } =
    [
        "All",
        "Logon & Folders",
        "Store Apps",
        "Scheduled Tasks",
        "Services",
        "Drivers",
        "Winlogon & Hooks",
        "Missing File"
    ];

    public string[] GroupByOptions { get; } =
    [
        "None",
        "Category",
        "Status",
        "Publisher",
        "Scope"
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
        set { if (SetProperty(ref _searchQuery, value)) ApplyFilterSortGroup(); }
    }

    public string CategoryFilter
    {
        get => _categoryFilter;
        set { if (SetProperty(ref _categoryFilter, value)) ApplyFilterSortGroup(); }
    }

    // Sub-tab strip selection; the category dropdown only applies while this is "All".
    public string TabFilter
    {
        get => _tabFilter;
        set
        {
            if (SetProperty(ref _tabFilter, value))
            {
                OnPropertyChanged(nameof(IsAllTab));
                ApplyFilterSortGroup();
            }
        }
    }

    public bool IsAllTab => string.Equals(_tabFilter, "All", StringComparison.Ordinal);

    public string StatusFilter
    {
        get => _statusFilter;
        set { if (SetProperty(ref _statusFilter, value)) ApplyFilterSortGroup(); }
    }

    public string GroupBy
    {
        get => _groupBy;
        set
        {
            if (SetProperty(ref _groupBy, value))
            {
                OnPropertyChanged(nameof(IsGrouped));
                OnPropertyChanged(nameof(IsFlat));
                ApplyFilterSortGroup();
            }
        }
    }

    public bool IsGrouped => !string.Equals(_groupBy, "None", StringComparison.OrdinalIgnoreCase);
    public bool IsFlat => !IsGrouped;

    public bool HideMicrosoft
    {
        get => _hideMicrosoft;
        set { if (SetProperty(ref _hideMicrosoft, value)) ApplyFilterSortGroup(); }
    }

    public string SortColumn
    {
        get => _sortColumn;
        private set
        {
            if (SetProperty(ref _sortColumn, value)) NotifySortGlyphs();
        }
    }

    public bool SortAscending
    {
        get => _sortAscending;
        private set
        {
            if (SetProperty(ref _sortAscending, value)) NotifySortGlyphs();
        }
    }

    public string StatusSortGlyph => GetSortGlyph("Status");
    public string EntrySortGlyph => GetSortGlyph("Entry");
    public string CategorySortGlyph => GetSortGlyph("Category");
    public string PublisherSortGlyph => GetSortGlyph("Publisher");
    public string ScopeSortGlyph => GetSortGlyph("Scope");
    public string LocationSortGlyph => GetSortGlyph("Location");

    private string GetSortGlyph(string col) =>
        string.Equals(_sortColumn, col, StringComparison.OrdinalIgnoreCase)
            ? (_sortAscending ? " ▲" : " ▼")
            : string.Empty;

    private void NotifySortGlyphs()
    {
        OnPropertyChanged(nameof(StatusSortGlyph));
        OnPropertyChanged(nameof(EntrySortGlyph));
        OnPropertyChanged(nameof(CategorySortGlyph));
        OnPropertyChanged(nameof(PublisherSortGlyph));
        OnPropertyChanged(nameof(ScopeSortGlyph));
        OnPropertyChanged(nameof(LocationSortGlyph));
    }

    public int TotalCount { get => _totalCount; private set => SetProperty(ref _totalCount, value); }
    public int EnabledCount { get => _enabledCount; private set => SetProperty(ref _enabledCount, value); }
    public int DisabledCount { get => _disabledCount; private set => SetProperty(ref _disabledCount, value); }
    public int MissingFileCount { get => _missingFileCount; private set => SetProperty(ref _missingFileCount, value); }
    public int ShownCount
    {
        get => _shownCount;
        private set
        {
            if (SetProperty(ref _shownCount, value))
                OnPropertyChanged(nameof(IsEmptyResults));
        }
    }

    public bool IsEmptyResults => !IsBusy && _allRows.Count > 0 && ShownCount == 0;

    public string StatusText { get => _statusText; set => SetProperty(ref _statusText, value); }

    public StartupRowViewModel? SelectedRow
    {
        get => _selectedRow;
        set
        {
            if (SetProperty(ref _selectedRow, value))
            {
                OnPropertyChanged(nameof(HasSelectedRow));
                OnPropertyChanged(nameof(SelectedCanOpenLocation));
                OnPropertyChanged(nameof(SelectedCanOpenRegedit));
                OnPropertyChanged(nameof(SelectedCanToggle));
                OnPropertyChanged(nameof(SelectedToggleLabel));
            }
        }
    }

    public bool HasSelectedRow => SelectedRow is not null;
    public bool SelectedCanOpenLocation => SelectedRow?.CanOpenLocation ?? false;
    public bool SelectedCanOpenRegedit => SelectedRow?.CanOpenRegedit ?? false;
    public bool SelectedCanToggle => SelectedRow?.CanToggleNow ?? false;
    public string SelectedToggleLabel => SelectedRow?.ToggleActionLabel ?? "Toggle";

    public bool BannerOpen { get => _bannerOpen; set => SetProperty(ref _bannerOpen, value); }
    public string BannerTitle { get => _bannerTitle; set => SetProperty(ref _bannerTitle, value); }
    public string BannerMessage { get => _bannerMessage; set => SetProperty(ref _bannerMessage, value); }
    public InfoBarSeverity BannerSeverity { get => _bannerSeverity; set => SetProperty(ref _bannerSeverity, value); }

    public void ToggleSort(string column)
    {
        if (string.Equals(_sortColumn, column, StringComparison.OrdinalIgnoreCase))
            SortAscending = !_sortAscending;
        else
        {
            _sortAscending = true;
            SortColumn = column;
            NotifySortGlyphs();
        }
        ApplyFilterSortGroup();
    }

    public void SetGroupByColumn(string groupBy)
    {
        GroupBy = string.Equals(_groupBy, groupBy, StringComparison.OrdinalIgnoreCase) ? "None" : groupBy;
    }

    public void ShowBanner(InfoBarSeverity severity, string title, string message)
    {
        BannerSeverity = severity;
        BannerTitle = title;
        BannerMessage = message;
        BannerOpen = true;
    }

    public async Task ScanAsync()
    {
        _scanCts?.Cancel();
        _scanCts?.Dispose();
        _scanCts = new CancellationTokenSource();
        var ct = _scanCts.Token;

        IsBusy = true;
        StatusText = "Scanning Registry, Startup folders, Store apps, Scheduled Tasks, Services, Drivers, and system hooks...";

        try
        {
            var sw = Stopwatch.StartNew();
            var entries = await StartupScannerService.ScanAsync(ct);
            sw.Stop();
            _lastScanMs = sw.ElapsedMilliseconds;
            _allRows = entries.Select(e => new StartupRowViewModel(e)).ToList();
            RefreshKpiCounters();
            ApplyFilterSortGroup();
        }
        catch (OperationCanceledException)
        {
            StatusText = "Startup scan cancelled.";
        }
        finally
        {
            IsBusy = false;
            OnPropertyChanged(nameof(IsEmptyResults));
        }
    }

    public async Task<StartupToggleResult> ToggleEntryAsync(StartupRowViewModel row, bool targetEnabled)
    {
        if (!row.CanToggle || row.IsToggling)
            return new StartupToggleResult(false, row.State, "Entry cannot be toggled.");

        row.IsToggling = true;
        try
        {
            var result = await Task.Run(() => StartupScannerService.SetEnabled(row.Entry, targetEnabled));
            if (result.Succeeded)
            {
                row.UpdateState(result.NewState);
                RefreshKpiCounters();
                if (SelectedRow == row)
                    OnPropertyChanged(nameof(SelectedToggleLabel));
                ShowBanner(InfoBarSeverity.Success, targetEnabled ? "Startup Enabled" : "Startup Disabled", result.Message);
                if (StatusFilter != "All" || GroupBy == "Status")
                    ApplyFilterSortGroup();
            }
            else
            {
                ShowBanner(result.RequiresElevation ? InfoBarSeverity.Warning : InfoBarSeverity.Error,
                    result.RequiresElevation ? "Administrator Required" : "Status Change Failed",
                    result.Message);
            }
            return result;
        }
        finally
        {
            row.IsToggling = false;
            if (SelectedRow == row)
                OnPropertyChanged(nameof(SelectedCanToggle));
        }
    }

    private void RefreshKpiCounters()
    {
        TotalCount = _allRows.Count;
        EnabledCount = _allRows.Count(r => r.State == StartupState.Enabled && r.FileExists);
        DisabledCount = _allRows.Count(r => r.State == StartupState.Disabled);
        MissingFileCount = _allRows.Count(r => !r.FileExists);
    }

    private void ApplyFilterSortGroup()
    {
        IEnumerable<StartupRowViewModel> filtered = _allRows;

        if (HideMicrosoft)
            filtered = filtered.Where(r => !r.IsMicrosoft);

        filtered = StatusFilter switch
        {
            "Enabled"  => filtered.Where(r => r.State == StartupState.Enabled && r.FileExists),
            "Disabled" => filtered.Where(r => r.State == StartupState.Disabled),
            "Missing"  => filtered.Where(r => !r.FileExists),
            _          => filtered
        };

        filtered = (IsAllTab ? CategoryFilter : TabFilter) switch
        {
            "Logon & Folders"  => filtered.Where(r => r.Entry.Category is StartupCategory.Logon or StartupCategory.StartupFolder),
            "Store Apps"       => filtered.Where(r => r.Entry.Category == StartupCategory.StoreApp),
            "Scheduled Tasks"  => filtered.Where(r => r.Entry.Category == StartupCategory.ScheduledTask),
            "Services"         => filtered.Where(r => r.Entry.Category == StartupCategory.Service),
            "Drivers"          => filtered.Where(r => r.Entry.Category == StartupCategory.Driver),
            "Winlogon & Hooks" => filtered.Where(r => r.Entry.Category is StartupCategory.Winlogon or StartupCategory.ExplorerHook or StartupCategory.BootExecute or StartupCategory.LsaAndNetwork or StartupCategory.ImageHijack or StartupCategory.CommandProcessor),
            "Missing File"     => filtered.Where(r => !r.Entry.FileExists),
            _                  => filtered
        };

        if (!string.IsNullOrWhiteSpace(SearchQuery))
        {
            string q = SearchQuery.Trim();
            filtered = filtered.Where(r =>
                r.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Command.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Publisher.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.Location.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.CategoryLabel.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                r.ScopeLabel.Contains(q, StringComparison.OrdinalIgnoreCase));
        }

        IOrderedEnumerable<StartupRowViewModel> ordered = _sortColumn switch
        {
            "Status"    => _sortAscending ? filtered.OrderBy(r => r.StateLabel, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.StateLabel, StringComparer.OrdinalIgnoreCase),
            "Category"  => _sortAscending ? filtered.OrderBy(r => r.CategoryLabel, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.CategoryLabel, StringComparer.OrdinalIgnoreCase),
            "Publisher" => _sortAscending ? filtered.OrderBy(r => r.Publisher, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.Publisher, StringComparer.OrdinalIgnoreCase),
            "Scope"     => _sortAscending ? filtered.OrderBy(r => r.ScopeLabel, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.ScopeLabel, StringComparer.OrdinalIgnoreCase),
            "Location"  => _sortAscending ? filtered.OrderBy(r => r.Location, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.Location, StringComparer.OrdinalIgnoreCase),
            _           => _sortAscending ? filtered.OrderBy(r => r.Name, StringComparer.OrdinalIgnoreCase) : filtered.OrderByDescending(r => r.Name, StringComparer.OrdinalIgnoreCase),
        };

        var list = ordered.ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        ShownCount = list.Count;

        if (IsGrouped)
        {
            Groups.Clear();
            var grouped = _groupBy switch
            {
                "Status"    => list.GroupBy(r => r.StateLabel).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
                "Publisher" => list.GroupBy(r => r.Publisher).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
                "Scope"     => list.GroupBy(r => r.ScopeLabel).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
                _           => list.GroupBy(r => r.CategoryLabel).OrderBy(g => g.Key, StringComparer.OrdinalIgnoreCase),
            };

            foreach (var g in grouped)
            {
                var first = g.First();
                Groups.Add(new StartupGroup(g.Key, first.CategoryIconGlyph, first.CategoryAccentHex, g));
            }
        }
        else
        {
            Rows.Clear();
            foreach (var item in list)
                Rows.Add(item);
        }

        int missing = list.Count(r => !r.Entry.FileExists);
        int disabled = list.Count(r => r.Entry.State == StartupState.Disabled);
        StatusText = $"{list.Count} of {_allRows.Count} startup entries shown · {disabled} disabled · {missing} missing file · sorted by {_sortColumn} ({(_sortAscending ? "asc" : "desc")}) · {_lastScanMs} ms";
    }
}
