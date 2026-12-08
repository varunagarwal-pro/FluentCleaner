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

    private void Row_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (sender is FrameworkElement { DataContext: StartupRowViewModel row })
        {
            ViewModel.SelectedRow = row;
            var flyout = new MenuFlyout();

            if (row.CanOpenLocation)
            {
                var openLoc = new MenuFlyoutItem { Text = "Open File Location" };
                openLoc.Click += (_, _) => OpenFileLocation(row.TargetPath);
                flyout.Items.Add(openLoc);
            }

            if (row.CanOpenRegedit)
            {
                var openReg = new MenuFlyoutItem { Text = "Open in Registry Editor" };
                openReg.Click += (_, _) => OpenInRegedit(row.Entry.RegistryKeyPath!);
                flyout.Items.Add(openReg);
            }

            var copyCmd = new MenuFlyoutItem { Text = "Copy Command" };
            copyCmd.Click += (_, _) => CopyText(row.Command);
            flyout.Items.Add(copyCmd);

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
            Process.Start(new ProcessStartInfo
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

            using (var regeditKey = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Applets\Regedit"))
            {
                regeditKey?.SetValue("LastKey", normalized);
            }

            Process.Start(new ProcessStartInfo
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
