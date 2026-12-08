using FluentCleaner.Models;
using FluentCleaner.Services;
using Xunit;

namespace FluentCleaner.Tests;

public class StartupScannerTests
{
    [Fact]
    public void DecodeStartupApproved_RecognizesEnabledAndDisabledBytes()
    {
        Assert.Equal(StartupState.Enabled, StartupScannerService.DecodeStartupApproved(null));
        Assert.Equal(StartupState.Enabled, StartupScannerService.DecodeStartupApproved([0x02, 0x00, 0x00, 0x00]));
        Assert.Equal(StartupState.Enabled, StartupScannerService.DecodeStartupApproved([0x06, 0x00, 0x00, 0x00]));
        Assert.Equal(StartupState.Disabled, StartupScannerService.DecodeStartupApproved([0x03, 0x00, 0x00, 0x00]));
        Assert.Equal(StartupState.Disabled, StartupScannerService.DecodeStartupApproved([0x07, 0x00, 0x00, 0x00]));
    }

    [Fact]
    public void ExtractExecutablePath_HandlesQuotedAndArgumentedCommands()
    {
        Assert.Equal(
            @"C:\Program Files\App\app.exe",
            StartupScannerService.ExtractExecutablePath("\"C:\\Program Files\\App\\app.exe\" --minimized"));

        Assert.Equal(
            @"C:\Tools\helper.exe",
            StartupScannerService.ExtractExecutablePath(@"C:\Tools\helper.exe /silent"));

        string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
        Assert.Equal(
            Path.Combine(sysRoot, "System32", "svchost.exe"),
            StartupScannerService.ExtractExecutablePath(@"\SystemRoot\System32\svchost.exe -k netsvcs"));
    }

    [Fact]
    public async Task ScanAsync_EnumeratesRealWindowsStartupEntries()
    {
        var entries = await StartupScannerService.ScanAsync();
        Assert.NotEmpty(entries);
        Assert.Contains(entries, e => e.Category is StartupCategory.Service or StartupCategory.Driver or StartupCategory.ScheduledTask);
    }
}
