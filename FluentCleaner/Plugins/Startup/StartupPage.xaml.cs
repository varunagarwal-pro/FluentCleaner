using System.Diagnostics;
using FluentCleaner.Views;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.Win32;
using Windows.ApplicationModel.DataTransfer;

namespace FluentCleaner.Plugins.Startup;

public sealed partial class StartupPage : Page, ISearchablePage, IPageActions, IRefreshablePage
{
    public StartupPageViewModel ViewModel { get; } = new();
    private bool _scanned;

    public StartupPage()
    {
        InitializeComponent();

        Loaded += async (_, _) =>
        {
            try
            {
                if (_scanned) return;
                _scanned = true;
                await ViewModel.ScanAsync();
            }
            catch (Exception ex) { ViewModel.StatusText = ex.Message; }
        };
    }

    public void OnSearch(string query) => ViewModel.SearchQuery = query;

    public async void Refresh()
    {
        try { await ViewModel.ScanAsync(); }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    public void BuildActions(MenuFlyout menu)
    {
        var refresh = new MenuFlyoutItem { Text = "Refresh Startup Entries", Icon = new FontIcon { Glyph = "\uE72C" } };
        refresh.Click += async (_, _) =>
        {
            try { await ViewModel.ScanAsync(); }
            catch (Exception ex) { ViewModel.StatusText = ex.Message; }
        };
        menu.Items.Add(refresh);
    }

    private async void Refresh_Click(object sender, RoutedEventArgs e)
    {
        try { await ViewModel.ScanAsync(); }
        catch (Exception ex) { ViewModel.StatusText = ex.Message; }
    }

    // --- KPI Card Quick Filters ---

    private void KpiAll_Click(object sender, RoutedEventArgs e) => ViewModel.StatusFilter = "All";
    private void KpiEnabled_Click(object sender, RoutedEventArgs e) => ViewModel.StatusFilter = ViewModel.StatusFilter == "Enabled" ? "All" : "Enabled";
    private void KpiDisabled_Click(object sender, RoutedEventArgs e) => ViewModel.StatusFilter = ViewModel.StatusFilter == "Disabled" ? "All" : "Disabled";
    private void KpiMissing_Click(object sender, RoutedEventArgs e) => ViewModel.StatusFilter = ViewModel.StatusFilter == "Missing" ? "All" : "Missing";

    private void CategoryTabs_SelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (sender.SelectedItem?.Tag is string tab)
            ViewModel.TabFilter = tab;
    }

    private void ResetFilters_Click(object sender, RoutedEventArgs e)
    {
        ViewModel.SearchQuery = string.Empty;
        ViewModel.CategoryFilter = "All";
        CategoryTabs.SelectedItem = CategoryTabs.Items[0];
        ViewModel.StatusFilter = "All";
        ViewModel.HideMicrosoft = false;
        ViewModel.GroupBy = "None";
    }

    // --- Clickable Column Header Sorting & Grouping ---

    private void SortStatus_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSort("Status");
    private void SortEntry_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSort("Entry");
    private void SortCategory_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSort("Category");
    private void SortPublisher_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSort("Publisher");
    private void SortLocation_Click(object sender, RoutedEventArgs e) => ViewModel.ToggleSort("Location");

    private void GroupHeader_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement { Tag: string groupName } el)
        {
            var menu = new MenuFlyout();
            var groupItem = new MenuFlyoutItem { Text = $"Group by {groupName}", Icon = new FontIcon { Glyph = "\uF168" } };
            groupItem.Click += (_, _) => ViewModel.SetGroupByColumn(groupName);
            menu.Items.Add(groupItem);

            if (ViewModel.IsGrouped)
            {
                var clearGroup = new MenuFlyoutItem { Text = "Clear Grouping", Icon = new FontIcon { Glyph = "\uE711" } };
                clearGroup.Click += (_, _) => ViewModel.GroupBy = "None";
                menu.Items.Add(clearGroup);
            }

            menu.ShowAt(el, new FlyoutShowOptions { Position = e.GetPosition(el) });
            e.Handled = true;
        }
    }

    // --- Inline Status Toggle & Selected Toggle ---

    private async void RowToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleSwitch toggle || toggle.DataContext is not StartupRowViewModel row)
            return;

        // Ignore programmatic sync events where ToggleSwitch already matches the row's model state
        if (toggle.IsOn == row.IsEnabled)
            return;

        try
        {
            var result = await ViewModel.ToggleEntryAsync(row, toggle.IsOn);
            if (!result.Succeeded)
                toggle.IsOn = row.IsEnabled; // Revert visual toggle if OS rejected the change
        }
        catch (Exception ex)
        {
            toggle.IsOn = row.IsEnabled;
            ViewModel.ShowBanner(InfoBarSeverity.Error, "Toggle Error", ex.Message);
        }
    }

    private async void ToggleSelected_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { CanToggle: true } row)
        {
            try { await ViewModel.ToggleEntryAsync(row, !row.IsEnabled); }
            catch (Exception ex) { ViewModel.ShowBanner(InfoBarSeverity.Error, "Toggle Error", ex.Message); }
        }
    }

    // --- Context Menu & Actions ---

    private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: StartupRowViewModel row })
        {
            ViewModel.SelectedRow = row;
            var flyout = new MenuFlyout();

            if (row.CanToggle)
            {
                var toggleItem = new MenuFlyoutItem
                {
                    Text = row.IsEnabled ? "Disable Startup Entry" : "Enable Startup Entry",
                    Icon = new FontIcon { Glyph = row.IsEnabled ? "\uE711" : "\uE73E" }
                };
                toggleItem.Click += async (_, _) =>
                {
                    try { await ViewModel.ToggleEntryAsync(row, !row.IsEnabled); }
                    catch (Exception ex) { ViewModel.ShowBanner(InfoBarSeverity.Error, "Toggle Error", ex.Message); }
                };
                flyout.Items.Add(toggleItem);
                flyout.Items.Add(new MenuFlyoutSeparator());
            }

            if (row.CanOpenLocation)
            {
                var openLoc = new MenuFlyoutItem { Text = "Open File Location", Icon = new FontIcon { Glyph = "\uE8DA" } };
                openLoc.Click += (_, _) => OpenFileLocation(row.TargetPath);
                flyout.Items.Add(openLoc);
            }

            if (row.CanOpenRegedit)
            {
                var openReg = new MenuFlyoutItem { Text = "Open in Registry Editor", Icon = new FontIcon { Glyph = "\uE943" } };
                openReg.Click += (_, _) => OpenInRegedit(row.Entry.RegistryKeyPath!);
                flyout.Items.Add(openReg);
            }

            var copyCmd = new MenuFlyoutItem { Text = "Copy Command", Icon = new FontIcon { Glyph = "\uE8C8" } };
            copyCmd.Click += (_, _) => CopyText(row.Command);
            flyout.Items.Add(copyCmd);

            var copyLoc = new MenuFlyoutItem { Text = "Copy Location", Icon = new FontIcon { Glyph = "\uE71B" } };
            copyLoc.Click += (_, _) => CopyText(row.Location);
            flyout.Items.Add(copyLoc);

            flyout.Items.Add(new MenuFlyoutSeparator());

            var grpSub = new MenuFlyoutSubItem { Text = "Group List By", Icon = new FontIcon { Glyph = "\uF168" } };
            foreach (var opt in ViewModel.GroupByOptions)
            {
                var item = new MenuFlyoutItem { Text = opt };
                string captured = opt;
                item.Click += (_, _) => ViewModel.GroupBy = captured;
                grpSub.Items.Add(item);
            }
            flyout.Items.Add(grpSub);

            flyout.ShowAt(sender as FrameworkElement, new FlyoutShowOptions { Position = e.GetPosition(sender as UIElement) });
        }
    }

    private void OpenLocation_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { CanOpenLocation: true } row)
            OpenFileLocation(row.TargetPath);
    }

    private void OpenRegedit_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { CanOpenRegedit: true } row)
            OpenInRegedit(row.Entry.RegistryKeyPath!);
    }

    private void CopyCommand_Click(object sender, RoutedEventArgs e)
    {
        if (ViewModel.SelectedRow is { } row)
            CopyText(row.Command);
    }

    private static void OpenFileLocation(string filePath)
    {
        try
        {
            using var _ = Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = $"/select,\"{filePath}\"",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private static void OpenInRegedit(string keyPath)
    {
        try
        {
            string normalized = keyPath
                .Replace("HKLM\\", @"HKEY_LOCAL_MACHINE\")
                .Replace("HKCU\\", @"HKEY_CURRENT_USER\");
            if (!normalized.StartsWith(@"Computer\", StringComparison.OrdinalIgnoreCase))
                normalized = @"Computer\" + normalized;

            using (var regeditKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit"))
            {
                regeditKey?.SetValue("LastKey", normalized);
            }

            using var _ = Process.Start(new ProcessStartInfo
            {
                FileName = "regedit.exe",
                UseShellExecute = true
            });
        }
        catch { }
    }

    private static void CopyText(string text)
    {
        try
        {
            var pkg = new DataPackage();
            pkg.SetText(text);
            Clipboard.SetContent(pkg);
        }
        catch { }
    }
}
