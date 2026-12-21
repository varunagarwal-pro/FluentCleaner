using FluentCleaner.Models;
using FluentCleaner.Services;
using Xunit;

namespace FluentCleaner.Tests;

public class Winapp2AndBrowserSafetyTests
{
    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Winapp2.ini")))
            dir = dir.Parent;
        Assert.NotNull(dir);
        return dir!.FullName;
    }

    [Fact]
    public void Winapp2Parser_WarningEntries_ForceDefaultFalse()
    {
        var ini = """
            [Test Risky App *]
            LangSecRef=3021
            DetectFile=%LocalAppData%\TestApp
            Warning=This will delete your saved settings.
            FileKey1=%LocalAppData%\TestApp|*.dat
            """;
        var parser = new Winapp2Parser();
        var entries = parser.Parse(ini);
        Assert.Single(entries);
        Assert.False(entries[0].Default);
    }

    [Fact]
    public void Winapp2Parser_WebView2LoginData_DetectedAsSessionBreakingAndDefaultFalse()
    {
        var ini = """
            [Microsoft Outlook For Windows *]
            LangSecRef=3021
            DetectFile=%LocalAppData%\Microsoft\Olk
            FileKey1=%LocalAppData%\Microsoft\Olk\EBWebView\Default|Login Data*
            """;
        var parser = new Winapp2Parser();
        var entries = parser.Parse(ini);
        Assert.Single(entries);
        Assert.True(Winapp2Parser.IsSessionBreakingBrowserRule(entries[0]));
        Assert.False(entries[0].Default);
    }

    [Fact]
    public void Winapp2Parser_NonTop6BrowserSyncData_DetectedAsSessionBreakingAndDefaultFalse()
    {
        var ini = """
            [Arc Sync Data *]
            LangSecRef=3039
            DetectFile=%LocalAppData%\Packages\TheBrowserCompany.Arc_ttt1ap7aakyb4\LocalCache\Local\Arc\User Data
            FileKey1=%LocalAppData%\Packages\TheBrowserCompany.Arc_ttt1ap7aakyb4\LocalCache\Local\Arc\User Data\*\Sync Data|*|REMOVESELF
            """;
        var parser = new Winapp2Parser();
        var entries = parser.Parse(ini);
        Assert.Single(entries);
        Assert.True(Winapp2Parser.IsSessionBreakingBrowserRule(entries[0]));
        Assert.False(entries[0].Default);
    }

    [Theory]
    [InlineData("Mozilla Firefox Telemetry *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\parent.lock")]
    [InlineData("Mozilla Firefox Telemetry *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\security_state\data.bin")]
    [InlineData("Mozilla Firefox Caches *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\AlternateServices.txt")]
    [InlineData("Mozilla Firefox Caches *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\SiteSecurityServiceState.txt")]
    [InlineData("Mozilla Firefox Telemetry *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\cookies.sqlite")]
    [InlineData("Mozilla Firefox Telemetry *", @"C:\Users\u\AppData\Roaming\Mozilla\Firefox\Profiles\abc.default\sessionstore.jsonlz4")]
    public void CleaningService_ProtectedBrowserSessionFiles_BlockedAcrossNonCacheRules(string entryName, string filePath)
    {
        var entry = new CleanerEntry { Name = entryName };
        Assert.True(CleaningService.IsProtectedBrowserSessionFile(entry, filePath));
    }

    [Fact]
    public async Task Winapp2Ini_Dropbox_DoesNotDeleteTopLevelLocalAppDataFolder()
    {
        var winapp2Path = Path.Combine(FindRepoRoot(), "Winapp2.ini");
        var parser = new Winapp2Parser();
        var entries = await parser.ParseFileAsync(winapp2Path);
        var dropbox = entries.FirstOrDefault(e =>
            e.Name.Equals("Dropbox", StringComparison.OrdinalIgnoreCase) ||
            e.Name.Equals("Dropbox *", StringComparison.OrdinalIgnoreCase));
        Assert.NotNull(dropbox);
        Assert.DoesNotContain(dropbox!.FileKeys, fk =>
            fk.Path.TrimEnd('\\').Equals(@"%LocalAppData%\Dropbox", StringComparison.OrdinalIgnoreCase) &&
            fk.Pattern == "*.*");
    }

    [Fact]
    public async Task Winapp2Ini_AllWarningEntries_AreDefaultFalse()
    {
        var winapp2Path = Path.Combine(FindRepoRoot(), "Winapp2.ini");
        var parser = new Winapp2Parser();
        var entries = await parser.ParseFileAsync(winapp2Path);
        var riskyDefaults = entries.Where(e => !string.IsNullOrWhiteSpace(e.Warning) && e.Default).ToList();
        Assert.Empty(riskyDefaults);
    }

    [Fact]
    public void CleaningService_IsProtectedRootDirectory_BlocksEnvBaseDirs()
    {
        var temp = Path.GetFullPath(Path.GetTempPath()).TrimEnd('\\');
        var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData).TrimEnd('\\');
        Assert.True(CleaningService.IsProtectedRootDirectory(temp));
        Assert.True(CleaningService.IsProtectedRootDirectory(localAppData));
        Assert.False(CleaningService.IsProtectedRootDirectory(Path.Combine(temp, "MyAppCache")));
    }
}
