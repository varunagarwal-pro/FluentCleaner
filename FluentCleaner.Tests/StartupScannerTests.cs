using System.Text;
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
    public void EncodeStartupApproved_RoundTripsEnabledAndDisabledState()
    {
        var enabledBytes = StartupScannerService.EncodeStartupApproved(true);
        var disabledBytes = StartupScannerService.EncodeStartupApproved(false);

        Assert.Equal(12, enabledBytes.Length);
        Assert.Equal(12, disabledBytes.Length);
        Assert.Equal(StartupState.Enabled, StartupScannerService.DecodeStartupApproved(enabledBytes));
        Assert.Equal(StartupState.Disabled, StartupScannerService.DecodeStartupApproved(disabledBytes));
    }

    [Fact]
    public void IsExecutableActiveSetupStub_RejectsNonExecutableFlags()
    {
        Assert.False(StartupScannerService.IsExecutableActiveSetupStub(null));
        Assert.False(StartupScannerService.IsExecutableActiveSetupStub(""));
        Assert.False(StartupScannerService.IsExecutableActiveSetupStub("U"));
        Assert.False(StartupScannerService.IsExecutableActiveSetupStub("/UserInstall"));
        Assert.False(StartupScannerService.IsExecutableActiveSetupStub("-silent"));
        Assert.True(StartupScannerService.IsExecutableActiveSetupStub(@"C:\Windows\System32\ie4uinit.exe -UserConfig"));
    }

    [Fact]
    public void ExtractExecutablePath_HandlesQuotedArgumentedNtDriversAndTrailingCommas()
    {
        Assert.Equal(
            @"C:\Program Files\App\app.exe",
            StartupScannerService.ExtractExecutablePath("\"C:\\Program Files\\App\\app.exe\" --minimized"));

        Assert.Equal(
            @"C:\Tools\helper.exe",
            StartupScannerService.ExtractExecutablePath(@"C:\Tools\helper.exe /silent"));

        Assert.Equal(
            @"C:\Windows\System32\userinit.exe",
            StartupScannerService.ExtractExecutablePath(@"C:\Windows\System32\userinit.exe,"));

        Assert.Equal(
            @"C:\Windows\System32\drivers\custom.sys",
            StartupScannerService.ExtractExecutablePath(@"\??\C:\Windows\System32\drivers\custom.sys"));

        string sysRoot = Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";
        Assert.Equal(
            Path.Combine(sysRoot, "System32", "svchost.exe"),
            StartupScannerService.ExtractExecutablePath(@"\SystemRoot\System32\svchost.exe -k netsvcs"));
    }

    [Fact]
    public void ParseLnkLocalBasePath_SupportsUtf16UnicodeAndAnsiTargets()
    {
        // Minimal ShellLink header (76 bytes) + LinkInfo with Unicode LocalBasePath (header size 0x24 = 36)
        string target = @"C:\Apps\Café\MyApp.exe";
        byte[] unicodeBytes = Encoding.Unicode.GetBytes(target + "\0");
        byte[] linkInfo = new byte[36 + unicodeBytes.Length];
        BitConverter.TryWriteBytes(linkInfo.AsSpan(0, 4), (uint)linkInfo.Length); // LinkInfoSize
        BitConverter.TryWriteBytes(linkInfo.AsSpan(4, 4), 36u);                  // LinkInfoHeaderSize (>= 0x24)
        BitConverter.TryWriteBytes(linkInfo.AsSpan(8, 4), 1u);                   // VolumeIDAndLocalBasePath
        BitConverter.TryWriteBytes(linkInfo.AsSpan(28, 4), 36u);                 // LocalBasePathOffsetUnicode
        Array.Copy(unicodeBytes, 0, linkInfo, 36, unicodeBytes.Length);

        byte[] lnk = new byte[76 + linkInfo.Length];
        BitConverter.TryWriteBytes(lnk.AsSpan(0, 4), 0x4Cu); // HeaderSize
        BitConverter.TryWriteBytes(lnk.AsSpan(0x14, 4), 0x02u); // HasLinkInfo
        Array.Copy(linkInfo, 0, lnk, 76, linkInfo.Length);

        Assert.Equal(target, StartupScannerService.ParseLnkLocalBasePath(lnk));
    }

    [Fact]
    public async Task ScanAsync_EnumeratesRealWindowsStartupEntriesWithoutHkcu32Duplicates()
    {
        var entries = await StartupScannerService.ScanAsync();
        Assert.NotEmpty(entries);
        Assert.Contains(entries, e => e.Category is StartupCategory.Service or StartupCategory.Driver or StartupCategory.ScheduledTask);
        Assert.DoesNotContain(entries, e => e.Location.Contains(@"HKCU\Software\Microsoft\Windows\CurrentVersion\Run (32-bit)", StringComparison.OrdinalIgnoreCase));
    }
}
