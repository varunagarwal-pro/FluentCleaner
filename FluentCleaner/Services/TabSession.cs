using PageKind = FluentCleaner.Services.PluginCatalog.PageKind;

namespace FluentCleaner.Services;

// What opens on start: just the cleaner, or last time's tabs (Settings > General > Restore tabs).
// knows no TabView: MainWindow hands over the open pages on close and adds what comes back on start
public static class TabSession
{
    public static void Save(IEnumerable<Type> openPages)
    {
        var settings = AppSettings.Instance;
        settings.OpenTabs = settings.RestoreTabs
            ? openPages.Select(PluginCatalog.KindOf).OfType<PageKind>().Select(k => k.Fallback).ToList()
            : [];
        settings.Save();
    }

    // Pinned tabs always open first in alphabetical order: Cleaner, Settings, Startup, Tweaks.
    // Remaining saved tabs follow in last time's order; gone, switched-off, or already-pinned plugins drop out.
    public static List<PageKind> ToRestore()
    {
        var kinds = new List<PageKind>();
        foreach (var key in new[] { "Cleaner", "Settings", "Startup", "Tweaks" })
        {
            if (PluginCatalog.Find(key) is { } k && PluginCatalog.IsOn(k))
                kinds.Add(k);
        }

        if (!AppSettings.Instance.RestoreTabs) return kinds;

        var seenPinned = new HashSet<PageKind>(kinds);
        foreach (var key in AppSettings.Instance.OpenTabs)
        {
            if (PluginCatalog.Find(key) is not { } kind || !PluginCatalog.IsOn(kind)) continue;   //gone or switched off
            if (seenPinned.Remove(kind)) continue;  //that one's open already
            kinds.Add(kind);
        }
        return kinds;
    }
}
