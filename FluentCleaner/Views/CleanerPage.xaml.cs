using CommunityToolkit.Mvvm.Input;
using FluentCleaner.Services;
using FluentCleaner.ViewModels;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Data;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Navigation;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.Storage.Pickers;
using WinRT.Interop;

namespace FluentCleaner.Views;

/// <summary>Cleaner page: entry tree on the left, results on the right, one footer.</summary>
public sealed partial class CleanerPage : Page, ISearchablePage, IPageActions, IRefreshablePage, IPaletteSource
{
    public CleanerPageViewModel ViewModel { get; } = new();
    public DatabasesViewModel Databases { get; } = new();   // the "Database" link down in the footer and its dialog

    private bool _loaded;
    private bool _isDraggingSplitter;
    private double _dragStartPointerX;
    private double _dragStartColumnWidth;
    private bool _sortDescending = true;

    public CleanerPage()
    {
        InitializeComponent();
        ViewModel.UiDispatcher = DispatcherQueue;

        // Restore remembered pane width from settings
        var savedWidth = AppSettings.Instance.CleanerPaneWidth;
        if (savedWidth >= 240 && savedWidth <= 650)
            LeftPaneColumn.Width = new GridLength(savedWidth);

        ViewModel.PropertyChanged += OnViewModelPropertyChanged;
        ViewModel.Categories.CollectionChanged += OnCategoriesChanged;
        Databases.Changed += Refresh;   // flipped a switch, updated, installed a pack? fresh rules right here, same as F5

        UpdateStatusBar();
        Loaded += async (_, _) =>
        {
            try
            {
                if (Application.Current is App app && app.MainWindow is { } mainWin)
                {
                    mainWin.Activated -= MainWindow_Activated;
                    mainWin.Activated += MainWindow_Activated;
                }

                if (_loaded) return;
                _loaded = true;

                ShowWhatsNewOnce();   // before the load, which saves a first run's selection
                var paths = AppSettings.Instance.ResolveDatabasePaths().ToList();
                if (paths.Count == 0) paths.Add(System.IO.Path.Combine(AppContext.BaseDirectory, "Winapp2.ini"));
                await ViewModel.LoadWinapp2Async(paths);
                Databases.Refresh();  // the link's dot and tooltip, after the cleaner is up
            }
            catch (Exception ex)
            {
                ViewModel.StatusText = $"Load failed: {ex.Message}";
            }
        };

        ActualThemeChanged += (_, _) => UpdateDonutChart();
        ViewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName is null or nameof(ViewModel.WindowsBytes) or nameof(ViewModel.BrowsersBytes)
                or nameof(ViewModel.DevAiBytes) or nameof(ViewModel.AppsBytes) or nameof(ViewModel.ScanProgress)
                or nameof(ViewModel.IsBusy))
            {
                DispatcherQueue.TryEnqueue(UpdateDonutChart);
            }
        };

        Unloaded += (_, _) =>
        {
            ViewModel.PropertyChanged -= OnViewModelPropertyChanged;
            ViewModel.Categories.CollectionChanged -= OnCategoriesChanged;
            if (Application.Current is App app && app.MainWindow is { } mainWin)
                mainWin.Activated -= MainWindow_Activated;
        };
    }

    private void Databases_Click(object sender, RoutedEventArgs e) => OpenDatabases();

    // the palette opens it too. a second dialog on top isn't allowed, that one just doesn't open
    private async void OpenDatabases()
    {
        Databases.Refresh();
        try { await new DatabasesDialog(Databases) { XamlRoot = XamlRoot, RequestedTheme = ActualTheme }.ShowAsync(); }
        catch { }
        Databases.Refresh();   // the dot, if Winapp2 got updated in there
    }

    // F5 and Refresh in the app menu. CanExecute keeps a second load from starting while one runs
    public void Refresh()
    {
        if (ViewModel.RefreshCommand.CanExecute(null))
            ViewModel.RefreshCommand.Execute(null);
    }

    private void MainWindow_Activated(object sender, WindowActivatedEventArgs args)
    {
        if (args.WindowActivationState != WindowActivationState.Deactivated && _loaded && !ViewModel.IsBusy)
            _ = ViewModel.RefreshRunningProcessesAsync();
    }

    // Once after an update. A fresh install has no saved selection yet and gets nothing.
    // Saved right away, so the bar doesn't come back if someone just ignores it.
    private void ShowWhatsNewOnce()
    {
        var settings = AppSettings.Instance;
        var now = AppInfo.VersionString;
        if (settings.ModernLastVersion == now) return;

        if (settings.ModernLastVersion is not null || settings.HasSavedCleanerSelection)
        {
            UpdateNotice.Message = ResourceService.Fmt("St_UpdatedTo", now);
            UpdateNotice.IsOpen = true;
        }

        settings.ModernLastVersion = now;
        settings.Save();
    }

    private async void WhatsNew_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            UpdateNotice.IsOpen = false;
            await AppLinks.OpenAsync(AppLinks.LatestRelease);
        }
        catch (Exception ex) { System.Diagnostics.Debug.WriteLine(ex); }
    }

    private void UpdateDonutChart()
    {
        if (DonutCanvas != null)
        {
            StorageDonutRenderer.Render(
                DonutCanvas,
                ViewModel.WindowsBytes,
                ViewModel.BrowsersBytes,
                ViewModel.DevAiBytes,
                ViewModel.AppsBytes,
                ViewModel.ScanProgress,
                ViewModel.IsBusy);
        }
    }

    protected override void OnNavigatedTo(NavigationEventArgs e)
    {
        base.OnNavigatedTo(e);
        if (_loaded)
        {
            _ = ViewModel.RefreshCustomEntriesAsync();
            ViewModel.RefreshFooterMetadata();
            ViewModel.RefreshSystemDriveInfo();
        }
    }

    // --- Keyboard Accelerators ------------------------------------------------

    private void AccelAnalyze_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.AnalyzeCommand.CanExecute(null))
            ViewModel.AnalyzeCommand.Execute(null);
        args.Handled = true;
    }

    private void AccelClean_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.CanRunCleaner)
            RunCleaner_Click(this, new RoutedEventArgs());
        args.Handled = true;
    }

    private void AccelEscape_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        if (ViewModel.IsBusy)
            ViewModel.CancelCommand.Execute(null);
        else if (ViewModel.IsShowingDetail)
            ViewModel.ClearDetailCommand.Execute(null);
        args.Handled = true;
    }

    // --- ISearchablePage ----------------------------------------------------------
    public void OnSearch(string text) => ViewModel.SearchText = text;

    // the count in the status bar is a link, links have no Flyout of their own
    private void Menu_Click(object sender, RoutedEventArgs e) => FlyoutBase.ShowAttachedFlyout((FrameworkElement)sender);


    // --- IPageActions ----------------------------------------------------------
    public void BuildActions(MenuFlyout flyout)
    {
        void Add(string label, Action action)
        {
            var item = new MenuFlyoutItem { Text = label };
            item.Click += (_, _) => action();
            flyout.Items.Add(item);
        }

        Add(ResourceService.Get("St_MenuSelectAll"), () => ViewModel.SelectAllCommand.Execute(null));
        Add(ResourceService.Get("St_MenuSelectNone"), () => ViewModel.SelectNoneCommand.Execute(null));
        Add(ResourceService.Get("St_MenuSelectDefaults"), () => ViewModel.SelectDefaultsCommand.Execute(null));
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add(ResourceService.Get("St_MenuExpandAll"), () => ViewModel.ExpandAllCommand.Execute(null));
        Add(ResourceService.Get("St_MenuCollapseAll"), () => ViewModel.CollapseAllCommand.Execute(null));
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add(ResourceService.Get("St_MenuSortDesc"), () => ViewModel.SortResultsDescCommand.Execute(null));
        Add(ResourceService.Get("St_MenuSortAsc"), () => ViewModel.SortResultsAscCommand.Execute(null));
        flyout.Items.Add(new MenuFlyoutSeparator());
        Add("Export Audit Report…", () => ExportReport_Click(this, new RoutedEventArgs()));
        Add(ResourceService.Get("St_MenuRefresh"), () => ViewModel.RefreshCommand.Execute(null));
    }

    // --- Audit Report Export --------------------------------------------------

    private async void ExportReport_Click(object sender, RoutedEventArgs e)
    {
        if (!ViewModel.CanExportReport) return;

        try
        {
            var picker = new FileSavePicker
            {
                SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
                SuggestedFileName      = $"FluentCleaner_Audit_{DateTime.Now:yyyyMMdd_HHmmss}"
            };
            picker.FileTypeChoices.Add("Markdown Report", [".md"]);
            picker.FileTypeChoices.Add("CSV Audit Log",   [".csv"]);

            var hwnd = WindowNative.GetWindowHandle(((App)Application.Current).MainWindow);
            InitializeWithWindow.Initialize(picker, hwnd);

            var file = await picker.PickSaveFileAsync();
            if (file is null) return;

            bool isCsv = file.Path.EndsWith(".csv", StringComparison.OrdinalIgnoreCase);
            var content = ViewModel.BuildAuditReport(csvFormat: isCsv);
            await File.WriteAllTextAsync(file.Path, content);

            ViewModel.StatusText = $"Audit report saved to {file.Name}";
            ViewModel.ShowBanner(InfoBarSeverity.Success, "Audit Report Exported", $"Saved to {file.Path}");
        }
        catch (Exception ex)
        {
            ViewModel.ShowBanner(InfoBarSeverity.Error, "Export Failed", ex.Message);
        }
    }

    // --- Sorting -------------------------------------------------------------

    private void OnViewModelPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(ViewModel.CatalogueCount) or nameof(ViewModel.SelectedCountSummary))
            UpdateStatusBar();
    }

    private void OnCategoriesChanged(object? sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e) => UpdateStatusBar();

    private void EntryCheck_Changed(object sender, RoutedEventArgs e) => UpdateStatusBar();

    private void UpdateStatusBar()
    {
        if (ViewModel.IsBusy || ViewModel.ResultLines.Count > 0) return;
        var entries = ViewModel.Categories.SelectMany(c => c.Entries).ToList();
        var total    = entries.Count;
        var selected = entries.Count(e => e.IsSelected);
        // Update status text visible in the footer bar (ViewModel.StatusText is bound in XAML)
        if (total > 0)
            ViewModel.StatusText =
                ResourceService.Fmt("St_StatusEntries", total, ViewModel.CatalogueCount) + "   " +
                ResourceService.Fmt("St_StatusSelected", selected);
    }

    // --- Inline Filter Pills ---------------------------------------------------

    private bool _isDialogOpen;

    private async void ShareSelection_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen) return;
        _isDialogOpen = true;
        try
        {
            (Application.Current as App)?.MainWindow?.ClearSearch();
            await FluentSeedDialog.OpenAsync(ViewModel, XamlRoot, ActualTheme);
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private async void UnlockLockedFiles_Click(object sender, RoutedEventArgs e)
    {
        if (_isDialogOpen || ViewModel.LastLockedFiles.Count == 0) return;
        _isDialogOpen = true;
        try
        {
            var dialog = new FileLocksmithDialog(ViewModel.LastLockedFiles)
            {
                XamlRoot       = XamlRoot,
                RequestedTheme = ActualTheme
            };
            await dialog.ShowAsync();
            ViewModel.RecordAdditionalLocksmithClean(dialog.AdditionalRemovedCount, dialog.AdditionalFreedBytes, dialog.RemainingLockedFiles);
        }
        finally
        {
            _isDialogOpen = false;
        }
    }

    private void RestartElevated_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var exe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(exe)) return;
            using var proc = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName        = exe,
                UseShellExecute = true,
                Verb            = "runas"
            });
            if (proc is null) return;

            try
            {
                if (((App)Application.Current).MainWindow is { } win)
                {
                    var size = win.AppWindow.Size;
                    AppSettings.Instance.WindowWidth  = size.Width;
                    AppSettings.Instance.WindowHeight = size.Height;
                    AppSettings.Instance.Save();
                }
            }
            catch { }

            Application.Current.Exit();
            Environment.Exit(0);
        }
        catch { }
    }

    private void FilterPill_Click(object sender, RoutedEventArgs e)
    {
        if (sender is ToggleButton { Tag: string mode })
        {
            ViewModel.FilterMode = mode;
            ((ToggleButton)sender).IsChecked = true;
        }
    }

    // --- Results & Detail Inspector -------------------------------------------

    private void ResultsListView_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ScanResultLine line && line.Result is not null)
            ViewModel.SelectedResultLine = line;
    }

    private void DetailList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not DetailLine { IsHeader: false } line) return;
        if (ViewModel.SelectedResultLine?.Result?.IsVirtualComHandler == true) return;
        var path = line.Text;
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("HK", StringComparison.OrdinalIgnoreCase) || !System.IO.Path.IsPathRooted(path)) return;

        using var _ = System.Diagnostics.Process.Start("explorer.exe", $"/select,\"{path}\"");
    }

    private void ExcludeFileInline_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { Tag: string path }) return;
        ExcludeFilePath(path);
    }

    private void ExcludeFile_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: string path }) return;
        ExcludeFilePath(path);
    }

    private void ExcludeFilePath(string path)
    {
        if (ViewModel.SelectedResultLine?.Result?.IsVirtualComHandler == true) return;
        if (string.IsNullOrWhiteSpace(path) || path.StartsWith("HK", StringComparison.OrdinalIgnoreCase) || !System.IO.Path.IsPathRooted(path)) return;

        var dir = System.IO.Path.GetDirectoryName(path);
        var file = System.IO.Path.GetFileName(path);
        if (string.IsNullOrEmpty(dir) || string.IsNullOrEmpty(file)) return;

        AddGlobalExclusion($"FILE|{dir}|{file}", ResourceService.Fmt("St_ExcludedFile", file));
    }

    private void ExcludeFolder_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedResultLine?.Result?.IsVirtualComHandler == true) return;
        if (sender is not MenuFlyoutItem { Tag: string path } || string.IsNullOrWhiteSpace(path)) return;
        if (path.StartsWith("HK", StringComparison.OrdinalIgnoreCase) || !System.IO.Path.IsPathRooted(path)) return;

        var dir = System.IO.Path.GetDirectoryName(path);
        if (string.IsNullOrEmpty(dir)) return;

        AddGlobalExclusion($"PATH|{dir}", ResourceService.Fmt("St_ExcludedFolder", dir));
    }

    private void AddGlobalExclusion(string rule, string status)
    {
        var settings = Services.AppSettings.Instance;
        if (settings.GlobalExclusions.Contains(rule, StringComparer.OrdinalIgnoreCase)) return;

        settings.GlobalExclusions.Add(rule);
        settings.GlobalExclusionsEnabled = true;
        settings.Save();
        ViewModel.StatusText = status;
        ViewModel.RefreshFooterMetadata();
        ViewModel.ShowBanner(InfoBarSeverity.Informational, "Exclusion Added", status, undoExclusionRule: rule);
    }

    // --- Inspector Toolbar Actions --------------------------------------------

    private async void DetailExplain_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedEntryVm is { } vm)
                await ShowAiExplanationAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    private void DetailRuleLab_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedEntryVm is { } vm)
            RuleLabPage.Open(vm.Entry.Name, vm.Entry.RawText);
    }

    private async void DetailClean_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedEntryVm is not { } vm) return;
            if (!await CheckRunningBrowsersAsync([vm])) return;
            if (!await ConfirmWarningsAsync(ViewModel.GetWarningsForEntry(vm))) return;

            await ViewModel.CleanSingleEntryAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    // --- Entry & Category Flyout Handlers -------------------------------------

    private async void EntryAnalyze_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuFlyoutItem { Tag: CleanerEntryViewModel vm })
                await ViewModel.AnalyzeSingleEntryAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    private async void EntryClean_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuFlyoutItem { Tag: CleanerEntryViewModel vm })
            {
                if (!await CheckRunningBrowsersAsync([vm])) return;
                if (!await ConfirmWarningsAsync(ViewModel.GetWarningsForEntry(vm))) return;

                await ViewModel.CleanSingleEntryAsync(vm);
            }
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    // takes the entry straight from the result, the tree may be filtered by the search
    private async void CleanDetail_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (ViewModel.SelectedResultLine?.Result?.Entry is { } entry)
                await CleanEntryAsync(new CleanerEntryViewModel(entry));
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    //the command palette (Ctrl+K): Database, the two buttons, admin, and from two letters on the entries that match
    // all loaded entries, not just what a search left in the tree. analyze or clean each, same road as the right-click menu
    public IEnumerable<PaletteItem> CommandsFor(string text)
    {
        var database = ResourceService.Get("SectionDatabase/Text");
        if (database.Contains(text, StringComparison.CurrentCultureIgnoreCase)) yield return new("", database, "", OpenDatabases);
        // Analyze and Run Cleaner like the buttons down right, only when they'd work. admin like the run header offers it
        var analyze = ResourceService.Get("BtnAnalyze/Content");
        if (ViewModel.AnalyzeCommand.CanExecute(null) && analyze.Contains(text, StringComparison.CurrentCultureIgnoreCase)) yield return new("", analyze, "", () => ViewModel.AnalyzeCommand.Execute(null));
        var run = ResourceService.Get("BtnRunCleaner/Content");
        if (ViewModel.CanRunCleaner && run.Contains(text, StringComparison.CurrentCultureIgnoreCase)) yield return new("", run, "", () => RunCleaner_Click(this, new()));
        var admin = ResourceService.Get("BtnRestartElevated/Text");
        if (!WinSysCleaner.IsElevated && !AppPaths.IsPackaged && admin.Contains(text, StringComparison.CurrentCultureIgnoreCase)) yield return new("", admin, "", () => RestartElevated_Click(this, new()));
        if (text.Length < 2) yield break;

        // whole categories first, folder icon so they don't pass for an entry. only the ticked ones get analyzed or cleaned
        foreach (var cat in ViewModel.Categories.Where(c => c.DisplayName.Contains(text, StringComparison.CurrentCultureIgnoreCase)).Take(3))
        {
            yield return new("", cat.AnalyzeText, "", async () => await ViewModel.AnalyzeCategoryAsync(cat));
            yield return new("", cat.CleanText, "", async () => await CleanCategoryAsync(cat));
        }

        foreach (var entry in ViewModel.LoadedEntries.Where(x => x.Name.Contains(text, StringComparison.CurrentCultureIgnoreCase)).Take(6))
        {
            // its row in the tree if it has one (size badge stays right), else a fresh one like the detail pane does
            var e = ViewModel.Categories.SelectMany(c => c.Entries).FirstOrDefault(v => v.Entry == entry) ?? new CleanerEntryViewModel(entry);
            yield return new("", ResourceService.Fmt("MenuAnalyzeNamed", e.Name), "", async () => await ViewModel.AnalyzeSingleEntryAsync(e));
            yield return new("", ResourceService.Fmt("MenuCleanNamed", e.Name), "", async () => await CleanEntryAsync(e));
        }
    }

    // same browser check and warnings as every other Clean button
    private async Task CleanEntryAsync(CleanerEntryViewModel vm)
    {
        if (!await CheckRunningBrowsersAsync(new[] { vm })) return;
        if (!await ConfirmWarningsAsync(ViewModel.GetWarningsForEntry(vm))) return;

        await ViewModel.CleanSingleEntryAsync(vm);
    }

    private async void EntryExplain_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuFlyoutItem { Tag: CleanerEntryViewModel vm })
                await ShowAiExplanationAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    private async Task ShowAiExplanationAsync(CleanerEntryViewModel vm)
    {
        var textBlock = new TextBlock
        {
            Text = ResourceService.Get("DlgExplainThinking"),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 420
        };

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            CornerRadius = new CornerRadius(8),
            Title = vm.Name,
            CloseButtonText = ResourceService.Get("DlgExplainClose"),
            Content = textBlock
        };

        var showTask = dialog.ShowAsync().AsTask();
        textBlock.Text = await AiExplainer.ExplainAsync(vm.Entry);
        await showTask;
    }

    private void EntrySource_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not MenuFlyoutItem { Tag: CleanerEntryViewModel vm }) return;
        RuleLabPage.Open(vm.Entry.Name, vm.Entry.RawText);
    }

    private async void CatAnalyze_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuFlyoutItem { Tag: CleanerCategoryViewModel vm })
                await ViewModel.AnalyzeCategoryAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    private async void CatClean_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (sender is MenuFlyoutItem { Tag: CleanerCategoryViewModel vm })
                await CleanCategoryAsync(vm);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    // the ticked ones in the category, after the same browser check and warnings. right-click and command palette both go here
    private async Task CleanCategoryAsync(CleanerCategoryViewModel vm)
    {
        if (!await CheckRunningBrowsersAsync(vm.Entries.Where(entry => entry.IsSelected).ToList())) return;
        if (!await ConfirmWarningsAsync(ViewModel.GetWarningsForCategory(vm))) return;

        await ViewModel.CleanCategoryAsync(vm);
    }

    private async void RunCleaner_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!ViewModel.RunCleanerCommand.CanExecute(null))
                return;

            // cleaning goes by everything ticked, so the warnings must see everything too, not just what the search shows
            (Application.Current as App)?.MainWindow?.ClearSearch();
            if (!await CheckRunningBrowsersAsync()) return;
            if (!await ConfirmWarningsAsync(ViewModel.GetWarningsForSelectedEntries()))
                return;

            await ((IAsyncRelayCommand)ViewModel.RunCleanerCommand).ExecuteAsync(null);
        }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    // --- Safety Dialogs -------------------------------------------------------

    private async Task<bool> CheckRunningBrowsersAsync(IEnumerable<CleanerEntryViewModel>? selectedEntries = null)
    {
        if (AppSettings.Instance.HideWarnings) return true;
        var active = (selectedEntries ?? ViewModel.Categories.SelectMany(c => c.Entries).Where(e => e.IsSelected)).ToList();
        if (active.Count == 0)
            return true;

        var snapshot = await ProcessDetectionService.GetRunningProcessesAsync(forceRefresh: true);
        var running = active
            .Select(e => ProcessDetectionService.IsProcessRunning(e.Entry, out var procName, snapshot) ? procName : null)
            .Where(name => !string.IsNullOrWhiteSpace(name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        if (running.Count == 0)
            return true;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            CornerRadius = new CornerRadius(8),
            Title = ResourceService.Get("DlgBrowsersTitle"),
            PrimaryButtonText = ResourceService.Get("DlgBrowsersContinue"),
            CloseButtonText = ResourceService.Get("DlgBrowsersCancel"),
            DefaultButton = ContentDialogButton.Close,
            Content = ResourceService.Fmt("DlgBrowsersMessage", string.Join(", ", running))
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    private async Task<bool> ConfirmWarningsAsync(IReadOnlyList<string> warnings)
    {
        if (warnings.Count == 0 || AppSettings.Instance.HideWarnings) return true;

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            RequestedTheme = ActualTheme,
            CornerRadius = new CornerRadius(8),
            Title = ResourceService.Get("DlgWarningTitle"),
            PrimaryButtonText = ResourceService.Get("DlgWarningContinue"),
            CloseButtonText = ResourceService.Get("DlgWarningCancel"),
            DefaultButton = ContentDialogButton.Close,
            Content = new ScrollViewer
            {
                MaxHeight = 360,
                Content = new TextBlock
                {
                    Text =
                        ResourceService.Get("DlgWarningMessage") +
                        $"{Environment.NewLine}{Environment.NewLine}" +
                        string.Join($"{Environment.NewLine}{Environment.NewLine}", warnings),
                    TextWrapping = TextWrapping.Wrap
                }
            }
        };

        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    // --- Row Hover Accent -----------------------------------------------------

    private void CatHeader_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        SetMenuButtonOpacity(sender, 1.0);

    private void CatHeader_PointerExited(object sender, PointerRoutedEventArgs e) =>
        SetMenuButtonOpacity(sender, 0.25);

    private void HistorySparklineFlyout_Opening(object sender, object e)
    {
        if (HistorySparklineCanvas is null) return;
        HistorySparklineCanvas.Children.Clear();

        var recent = AppSettings.Instance.CleanHistory.TakeLast(30).ToList();
        if (recent.Count == 0)
        {
            HistorySparklineCaption.Text = "No completed cleans recorded yet.";
            return;
        }

        double w = HistorySparklineCanvas.Width;
        double h = HistorySparklineCanvas.Height;
        long maxBytes = Math.Max(1, recent.Max(r => r.BytesFreed));
        long totalBytes = recent.Sum(r => r.BytesFreed);

        var line = new Polyline
        {
            Stroke          = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 56, 189, 248)),
            StrokeThickness = 2,
            StrokeLineJoin  = PenLineJoin.Round
        };
        var area = new Polygon
        {
            Fill = new SolidColorBrush(Windows.UI.Color.FromArgb(42, 56, 189, 248))
        };

        area.Points.Add(new Point(0, h));
        for (int i = 0; i < recent.Count; i++)
        {
            double xPos = recent.Count == 1 ? w / 2.0 : (i * w / (recent.Count - 1));
            double yPos = h - 6 - ((recent[i].BytesFreed / (double)maxBytes) * (h - 14));
            var pt = new Point(xPos, yPos);
            line.Points.Add(pt);
            area.Points.Add(pt);
        }
        area.Points.Add(new Point(recent.Count == 1 ? w / 2.0 : w, h));

        HistorySparklineCanvas.Children.Add(area);
        HistorySparklineCanvas.Children.Add(line);
        HistorySparklineCaption.Text = $"{recent.Count} cleans · Peak: {FluentCleaner.Models.ScanResult.FormatBytes(maxBytes)} · Total: {FluentCleaner.Models.ScanResult.FormatBytes(totalBytes)}";
    }

    private void EntryRow_PointerEntered(object sender, PointerRoutedEventArgs e) =>
        SetMenuButtonOpacity(sender, 1.0);

    private void EntryRow_PointerExited(object sender, PointerRoutedEventArgs e) =>
        SetMenuButtonOpacity(sender, 0.35);

    private static void SetMenuButtonOpacity(object sender, double opacity)
    {
        if (sender is Grid g)
            foreach (var btn in g.Children.OfType<Button>())
                btn.Opacity = opacity;
    }

    // --- Interactive Pane Splitter (§8.2) -------------------------------------

    private void PaneSplitter_PointerEntered(object sender, PointerRoutedEventArgs e)
    {
        ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
        if (!_isDraggingSplitter && Application.Current.Resources.TryGetValue("AccentFillColorDefaultBrush", out var brush))
            PaneSplitterLine.Fill = (Brush)brush;
    }

    private void PaneSplitter_PointerExited(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingSplitter)
        {
            ProtectedCursor = null;
            if (Application.Current.Resources.TryGetValue("DividerStrokeColorDefaultBrush", out var brush))
                PaneSplitterLine.Fill = (Brush)brush;
        }
    }

    private void PaneSplitter_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(PaneSplitter).Properties.IsLeftButtonPressed) return;

        _isDraggingSplitter = true;
        PaneSplitter.CapturePointer(e.Pointer);
        _dragStartPointerX = e.GetCurrentPoint(this).Position.X;
        _dragStartColumnWidth = LeftPaneColumn.ActualWidth;

        if (Application.Current.Resources.TryGetValue("AccentFillColorDefaultBrush", out var brush))
            PaneSplitterLine.Fill = (Brush)brush;

        e.Handled = true;
    }

    private void PaneSplitter_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        if (!_isDraggingSplitter) return;

        var currentX = e.GetCurrentPoint(this).Position.X;
        var delta = currentX - _dragStartPointerX;
        var maxAllowed = Math.Max(260, ActualWidth - 340);
        var targetWidth = Math.Clamp(_dragStartColumnWidth + delta, 240, Math.Min(650, maxAllowed));

        LeftPaneColumn.Width = new GridLength(targetWidth);
        e.Handled = true;
    }

    private void PaneSplitter_PointerReleased(object sender, PointerRoutedEventArgs e) =>
        EndSplitterDrag(e);

    private void PaneSplitter_PointerCaptureLost(object sender, PointerRoutedEventArgs e) =>
        EndSplitterDrag(e);

    private void EndSplitterDrag(PointerRoutedEventArgs e)
    {
        if (!_isDraggingSplitter) return;

        _isDraggingSplitter = false;
        try { PaneSplitter.ReleasePointerCapture(e.Pointer); } catch { }

        ProtectedCursor = null;
        if (Application.Current.Resources.TryGetValue("DividerStrokeColorDefaultBrush", out var brush))
            PaneSplitterLine.Fill = (Brush)brush;

        var newWidth = LeftPaneColumn.ActualWidth;
        if (newWidth >= 240)
        {
            AppSettings.Instance.CleanerPaneWidth = newWidth;
            AppSettings.Instance.Save();
        }
        e.Handled = true;
    }
}
/// <summary>Tree chevron: collapsed points right, expanded points down.</summary>
public partial class BoolToChevronConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language) =>
        ((char)(value is true ? 0xE70D : 0xE76C)).ToString();

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotImplementedException();
}

/// <summary>Type column in the detail list.</summary>
public partial class PathKindConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, string language)
    {
        if (value is not string s || string.IsNullOrWhiteSpace(s)) return "";
        if (s.StartsWith("HK", StringComparison.OrdinalIgnoreCase)) return "Registry";

        var ext = System.IO.Path.GetExtension(s);
        return string.IsNullOrEmpty(ext) ? "File" : ext.TrimStart('.').ToUpperInvariant();
    }

    public object ConvertBack(object value, Type targetType, object parameter, string language) =>
        throw new NotImplementedException();
}
