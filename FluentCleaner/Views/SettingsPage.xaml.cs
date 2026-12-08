using FluentCleaner.ViewModels;
using FluentCleaner.Views.Settings;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media.Animation;

namespace FluentCleaner.Views;

// Settings shell: section list left, one page per section right (Views/Settings).
// new section = new page + one line in Sections + one ListViewItem
public sealed partial class SettingsPage : Page
{
    private static readonly Dictionary<string, Type> Sections = new()
    {
        ["General"]    = typeof(GeneralSettingsPage),
        ["Cookies"]    = typeof(CookiesSettingsView),
        ["Exclusions"] = typeof(ExclusionsSettingsPage),
        ["Tasks"]      = typeof(TasksSettingsPage),
        ["History"]    = typeof(HistorySettingsPage),
        ["AI"]         = typeof(AiSettingsPage),
        ["Scheduler"]  = typeof(SchedulerSettingsPage),
        ["About"]      = typeof(AboutSettingsPage),
    };

    // one ViewModel for all section pages, handed over on navigation
    public SettingsPageViewModel ViewModel { get; } = new();

    public SettingsPage()
    {
        InitializeComponent();
        SettingsNav.SelectedIndex = 3;   // opens General

        // every time the tab shows: re-read settings.json (a right-click exclusion may have changed it)
        Loaded += (_, _) => ViewModel.Refresh();
    }

    private void SettingsNav_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (SectionFrame is null) return;
        if (SettingsNav.SelectedItem is not ListViewItem { Tag: string tag } || !Sections.TryGetValue(tag, out var page)) return;
        SectionFrame.Navigate(page, ViewModel, new SuppressNavigationTransitionInfo());
    }
}
