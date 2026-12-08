using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text;
using System.Xml.Linq;
using FluentCleaner.Models;
using Microsoft.Win32;

namespace FluentCleaner.Services;

/// <summary>
/// Parallel, NativeAOT-safe enumerator for Windows Auto-Start Extensibility Points (ASEPs).
/// </summary>
public static class StartupScannerService
{
    private static readonly string SystemRoot =
        Environment.GetEnvironmentVariable("SystemRoot") ?? @"C:\Windows";

    public static async Task<IReadOnlyList<StartupEntry>> ScanAsync(CancellationToken ct = default)
    {
        var results = new ConcurrentBag<StartupEntry>();
        var fileCache = new ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)>(StringComparer.OrdinalIgnoreCase);
        var parallel = new ParallelOptions
        {
            CancellationToken = ct,
            MaxDegreeOfParallelism = Math.Max(4, Environment.ProcessorCount * 2)
        };

        await Task.WhenAll(
            Task.Run(() => ScanRunKeys(results, fileCache, parallel), ct),
            Task.Run(() => ScanStartupFolders(results, fileCache, parallel), ct),
            Task.Run(() => ScanStoreStartupTasks(results, parallel), ct),
            Task.Run(() => ScanScheduledTasks(results, fileCache, parallel), ct),
            Task.Run(() => ScanServicesAndDrivers(results, fileCache, parallel), ct),
            Task.Run(() => ScanWinlogonAndAppInit(results, fileCache), ct),
            Task.Run(() => ScanExplorerHooks(results, fileCache, parallel), ct),
            Task.Run(() => ScanBootExecuteAndLsa(results, fileCache), ct),
            Task.Run(() => ScanIfeoAndCommandProcessor(results, fileCache, parallel), ct),
            Task.Run(() => ScanPrintMonitorsAndActiveSetup(results, fileCache, parallel), ct)
        ).ConfigureAwait(false);

        return results
            .OrderBy(e => e.Category)
            .ThenBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    // --- 1. Run / RunOnce / Policies / RunServices -------------------------

    private static void ScanRunKeys(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        var cuApprovedRun = ReadStartupApprovedMap(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
        var lmApprovedRun = ReadStartupApprovedMap(RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run");
        var lmApprovedRun32 = ReadStartupApprovedMap(RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32");

        var specs = new (RegistryHive Hive, RegistryView View, string SubKey, StartupScope Scope, string Arch, Dictionary<string, StartupState>? Approved)[]
        {
            (RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Run", StartupScope.CurrentUser, "x64", cuApprovedRun),
            (RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", StartupScope.CurrentUser, "x64", null),
            (RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", StartupScope.CurrentUser, "x64", null),
            (RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunServices", StartupScope.CurrentUser, "x64", null),
            (RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunServicesOnce", StartupScope.CurrentUser, "x64", null),

            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Run", StartupScope.AllUsers, "x64", lmApprovedRun),
            (RegistryHive.LocalMachine, RegistryView.Registry32, @"Software\Microsoft\Windows\CurrentVersion\Run", StartupScope.AllUsers, "x86", lmApprovedRun32),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", StartupScope.AllUsers, "x64", null),
            (RegistryHive.LocalMachine, RegistryView.Registry32, @"Software\Microsoft\Windows\CurrentVersion\RunOnce", StartupScope.AllUsers, "x86", null),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunOnceEx", StartupScope.AllUsers, "x64", null),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer\Run", StartupScope.AllUsers, "x64", null),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunServices", StartupScope.AllUsers, "x64", null),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\RunServicesOnce", StartupScope.AllUsers, "x64", null),
        };

        var seenIds = new ConcurrentDictionary<string, byte>(StringComparer.OrdinalIgnoreCase);
        Parallel.ForEach(specs, parallel, spec =>
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(spec.Hive, spec.View);
                using var key = baseKey.OpenSubKey(spec.SubKey);
                if (key is null) return;

                string hivePrefix = spec.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
                bool is32 = spec.View == RegistryView.Registry32;
                string regSubKey = is32 && spec.Hive == RegistryHive.LocalMachine && spec.SubKey.StartsWith(@"Software\", StringComparison.OrdinalIgnoreCase)
                    ? @"SOFTWARE\WOW6432Node\" + spec.SubKey.Substring(@"Software\".Length)
                    : spec.SubKey;
                string fullLocation = $@"{hivePrefix}\{regSubKey}" + (is32 ? " (32-bit)" : "");
                string regPath = $@"{hivePrefix}\{regSubKey}";
                bool canToggle = spec.Approved is not null;

                foreach (var valueName in key.GetValueNames())
                {
                    parallel.CancellationToken.ThrowIfCancellationRequested();
                    if (string.IsNullOrWhiteSpace(valueName)) continue;
                    var raw = key.GetValue(valueName)?.ToString();
                    if (string.IsNullOrWhiteSpace(raw)) continue;

                    string id = $"{fullLocation}::{valueName}";
                    if (!seenIds.TryAdd(id, 0)) continue;

                    var state = spec.Approved is not null && spec.Approved.TryGetValue(valueName, out var st)
                        ? st
                        : StartupState.Enabled;

                    results.Add(BuildEntry(
                        fileCache: fileCache,
                        id: id,
                        name: valueName,
                        command: raw!,
                        location: fullLocation,
                        registryKeyPath: regPath,
                        category: StartupCategory.Logon,
                        scope: spec.Scope,
                        arch: spec.Arch,
                        state: state,
                        registryValueName: valueName,
                        is32BitView: is32,
                        canToggle: canToggle));
                }
            }
            catch { }
        });
    }

    // --- 2. Startup Folders ------------------------------------------------

    private static void ScanStartupFolders(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        var cuApproved = ReadStartupApprovedMap(RegistryHive.CurrentUser, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder");
        var lmApproved = ReadStartupApprovedMap(RegistryHive.LocalMachine, RegistryView.Registry64, @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder");

        var folders = new (string Path, StartupScope Scope, string Label, Dictionary<string, StartupState> Approved)[]
        {
            (Environment.GetFolderPath(Environment.SpecialFolder.Startup), StartupScope.CurrentUser, "User Startup Folder", cuApproved),
            (Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), StartupScope.AllUsers, "Common Startup Folder", lmApproved),
        };

        Parallel.ForEach(folders, parallel, folder =>
        {
            if (string.IsNullOrWhiteSpace(folder.Path) || !Directory.Exists(folder.Path)) return;

            try
            {
                foreach (var file in Directory.EnumerateFiles(folder.Path))
                {
                    string fileName = Path.GetFileName(file);
                    if (fileName.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;

                    string command = file;
                    if (file.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase))
                    {
                        var resolved = TryResolveLnkTarget(file);
                        if (!string.IsNullOrWhiteSpace(resolved)) command = resolved!;
                    }

                    var state = folder.Approved.TryGetValue(fileName, out var s) ? s : StartupState.Enabled;

                    results.Add(BuildEntry(
                        fileCache: fileCache,
                        id: $"Folder::{file}",
                        name: Path.GetFileNameWithoutExtension(file),
                        command: command,
                        location: folder.Path,
                        registryKeyPath: null,
                        category: StartupCategory.StartupFolder,
                        scope: folder.Scope,
                        arch: "Any",
                        state: state,
                        detail: folder.Label,
                        registryValueName: fileName,
                        canToggle: true));
                }
            }
            catch { }
        });
    }

    // --- 3. Microsoft Store / UWP Startup Tasks ----------------------------

    private static void ScanStoreStartupTasks(ConcurrentBag<StartupEntry> results, ParallelOptions parallel)
    {
        const string rootPath = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";
        try
        {
            using var root = Registry.CurrentUser.OpenSubKey(rootPath);
            if (root is null) return;

            var pfns = root.GetSubKeyNames();
            Parallel.ForEach(pfns, parallel, pfn =>
            {
                try
                {
                    using var pkgKey = Registry.CurrentUser.OpenSubKey($@"{rootPath}\{pfn}");
                    if (pkgKey is null) return;

                    foreach (var taskId in pkgKey.GetSubKeyNames())
                    {
                        using var startupKey = pkgKey.OpenSubKey($@"{taskId}\StartupId");
                        if (startupKey is null) continue;

                        int? stateVal = startupKey.GetValue("State") as int?;
                        var state = stateVal switch
                        {
                            2 or 4 => StartupState.Enabled,
                            1 or 3 => StartupState.Disabled,
                            _ => StartupState.Unknown
                        };

                        string appName = pfn.Split('_')[0];
                        string fullKey = $@"HKCU\{rootPath}\{pfn}\{taskId}\StartupId";

                        results.Add(new StartupEntry(
                            Id: $"UWP::{pfn}::{taskId}",
                            Name: $"{appName} ({taskId})",
                            Command: pfn,
                            TargetPath: string.Empty,
                            Publisher: "Microsoft Store App",
                            Description: $"UWP StartupTask ({taskId})",
                            Location: fullKey,
                            RegistryKeyPath: fullKey,
                            Category: StartupCategory.StoreApp,
                            Scope: StartupScope.CurrentUser,
                            Architecture: "Store",
                            State: state,
                            FileExists: true,
                            Detail: $"State={stateVal?.ToString() ?? "?"}",
                            RegistryValueName: taskId,
                            CanToggle: true));
                    }
                }
                catch { }
            });
        }
        catch { }
    }

    // --- 4. Scheduled Tasks (Logon / Boot / Session Triggers) --------------

    private static void ScanScheduledTasks(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        string tasksDir = Path.Combine(SystemRoot, "System32", "Tasks");
        if (!Directory.Exists(tasksDir)) return;

        List<string> taskFiles;
        try
        {
            taskFiles = Directory.EnumerateFiles(tasksDir, "*", SearchOption.AllDirectories).ToList();
        }
        catch { return; }

        Parallel.ForEach(taskFiles, parallel, file =>
        {
            try
            {
                var doc = XDocument.Load(file);
                var root = doc.Root;
                if (root is null) return;
                XNamespace ns = root.Name.Namespace;

                var triggers = root.Element(ns + "Triggers");
                if (triggers is null) return;

                var triggerNames = triggers.Elements()
                    .Select(e => e.Name.LocalName)
                    .Where(n => n is "BootTrigger" or "LogonTrigger" or "SessionStateChangeTrigger")
                    .Distinct()
                    .ToList();

                if (triggerNames.Count == 0) return;

                var exec = root.Descendants(ns + "Exec").FirstOrDefault();
                string? cmd = exec?.Element(ns + "Command")?.Value;
                if (string.IsNullOrWhiteSpace(cmd)) return;

                string? args = exec?.Element(ns + "Arguments")?.Value;
                string fullCmd = string.IsNullOrWhiteSpace(args) ? cmd! : $"{cmd} {args}";

                string? enabledStr = root.Element(ns + "Settings")?.Element(ns + "Enabled")?.Value;
                bool allTriggersDisabled = triggers.Elements()
                    .Where(e => e.Name.LocalName is "BootTrigger" or "LogonTrigger" or "SessionStateChangeTrigger")
                    .All(e => string.Equals(e.Element(ns + "Enabled")?.Value, "false", StringComparison.OrdinalIgnoreCase));
                var state = string.Equals(enabledStr, "false", StringComparison.OrdinalIgnoreCase) || allTriggersDisabled
                    ? StartupState.Disabled
                    : StartupState.Enabled;

                string? author = root.Element(ns + "RegistrationInfo")?.Element(ns + "Author")?.Value;
                string? desc = root.Element(ns + "RegistrationInfo")?.Element(ns + "Description")?.Value;
                string? principalUser = root.Element(ns + "Principals")?.Element(ns + "Principal")?.Element(ns + "UserId")?.Value;
                var taskScope = !string.IsNullOrWhiteSpace(principalUser) &&
                                !principalUser.Equals("S-1-5-18", StringComparison.OrdinalIgnoreCase) &&
                                !principalUser.Contains("SYSTEM", StringComparison.OrdinalIgnoreCase)
                    ? StartupScope.CurrentUser
                    : StartupScope.System;

                string relPath = "\\" + file.Substring(tasksDir.Length).TrimStart('\\');
                string taskName = Path.GetFileName(file);

                results.Add(BuildEntry(
                    fileCache: fileCache,
                    id: $"Task::{relPath}",
                    name: taskName,
                    command: fullCmd,
                    location: $@"Task Scheduler: {relPath}",
                    registryKeyPath: $@"HKLM\SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree{relPath}",
                    category: StartupCategory.ScheduledTask,
                    scope: taskScope,
                    arch: "Any",
                    state: state,
                    publisherOverride: author,
                    descriptionOverride: desc,
                    detail: string.Join(", ", triggerNames),
                    registryValueName: relPath,
                    canToggle: true));
            }
            catch { }
        });
    }

    // --- 5. Auto-Start Services & Drivers ----------------------------------

    private static void ScanServicesAndDrivers(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        const string servicesRoot = @"SYSTEM\CurrentControlSet\Services";
        try
        {
            using var root = Registry.LocalMachine.OpenSubKey(servicesRoot);
            if (root is null) return;

            var subKeyNames = root.GetSubKeyNames();
            Parallel.ForEach(subKeyNames, parallel, svcName =>
            {
                try
                {
                    using var svcKey = Registry.LocalMachine.OpenSubKey($@"{servicesRoot}\{svcName}");
                    if (svcKey is null) return;

                    if (svcKey.GetValue("Start") is not int startVal || startVal > 2) return; // 0=Boot, 1=System, 2=Auto
                    if (svcKey.GetValue("Type") is not int typeVal) return;

                    string? imagePath = svcKey.GetValue("ImagePath")?.ToString();
                    if (string.IsNullOrWhiteSpace(imagePath)) return;

                    bool isDriver = (typeVal & 0x0F) != 0; // 1=Kernel, 2=FS, 8=Recognizer
                    string? serviceDll = null;
                    if (!isDriver)
                    {
                        using var paramKey = svcKey.OpenSubKey("Parameters");
                        serviceDll = paramKey?.GetValue("ServiceDll")?.ToString();
                    }

                    string displayName = svcKey.GetValue("DisplayName")?.ToString() ?? svcName;
                    if (displayName.StartsWith("@", StringComparison.Ordinal))
                        displayName = svcName;

                    string desc = svcKey.GetValue("Description")?.ToString() ?? string.Empty;
                    if (desc.StartsWith("@", StringComparison.Ordinal)) desc = string.Empty;

                    bool delayed = (svcKey.GetValue("DelayedAutostart") as int?) == 1;
                    string startMode = startVal switch
                    {
                        0 => "Boot",
                        1 => "System",
                        2 => delayed ? "Automatic (Delayed)" : "Automatic",
                        _ => startVal.ToString()
                    };

                    string command = string.IsNullOrWhiteSpace(serviceDll)
                        ? imagePath!
                        : $"{imagePath} -> {serviceDll}";

                    results.Add(BuildEntry(
                        fileCache: fileCache,
                        id: $"Service::{svcName}",
                        name: $"{svcName}" + (displayName != svcName ? $" ({displayName})" : ""),
                        command: command,
                        location: $@"HKLM\{servicesRoot}\{svcName}",
                        registryKeyPath: $@"HKLM\{servicesRoot}\{svcName}",
                        category: isDriver ? StartupCategory.Driver : StartupCategory.Service,
                        scope: StartupScope.System,
                        arch: "x64",
                        state: StartupState.Enabled,
                        targetOverride: string.IsNullOrWhiteSpace(serviceDll) ? imagePath : serviceDll,
                        descriptionOverride: desc,
                        detail: startMode,
                        registryValueName: svcName,
                        canToggle: !isDriver));
                }
                catch { }
            });
        }
        catch { }
    }

    // --- 6. Winlogon & AppInit_DLLs ----------------------------------------

    private static void ScanWinlogonAndAppInit(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache)
    {
        var winlogonSpecs = new (RegistryHive Hive, string SubKey, string[] ValueNames, StartupScope Scope)[]
        {
            (RegistryHive.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", ["Userinit", "Shell", "Taskman", "AppSetup", "System"], StartupScope.System),
            (RegistryHive.CurrentUser, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon", ["Shell", "Load", "Run"], StartupScope.CurrentUser),
        };

        foreach (var spec in winlogonSpecs)
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(spec.Hive, RegistryView.Registry64);
                using var key = baseKey.OpenSubKey(spec.SubKey);
                if (key is null) continue;

                string prefix = spec.Hive == RegistryHive.CurrentUser ? "HKCU" : "HKLM";
                string regPath = $@"{prefix}\{spec.SubKey}";

                foreach (var valName in spec.ValueNames)
                {
                    var val = key.GetValue(valName)?.ToString();
                    if (string.IsNullOrWhiteSpace(val)) continue;

                    results.Add(BuildEntry(
                        fileCache: fileCache,
                        id: $"Winlogon::{regPath}::{valName}",
                        name: $"Winlogon\\{valName}",
                        command: val!,
                        location: regPath,
                        registryKeyPath: regPath,
                        category: StartupCategory.Winlogon,
                        scope: spec.Scope,
                        arch: "x64",
                        state: StartupState.Enabled));
                }
            }
            catch { }
        }

        try
        {
            const string notifyPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Winlogon\Notify";
            using var notify = Registry.LocalMachine.OpenSubKey(notifyPath);
            if (notify is not null)
            {
                foreach (var sub in notify.GetSubKeyNames())
                {
                    using var subKey = notify.OpenSubKey(sub);
                    var dll = subKey?.GetValue("DllName")?.ToString();
                    if (string.IsNullOrWhiteSpace(dll)) continue;

                    results.Add(BuildEntry(
                        fileCache: fileCache,
                        id: $"WinlogonNotify::{sub}",
                        name: $"Winlogon Notify: {sub}",
                        command: dll!,
                        location: $@"HKLM\{notifyPath}\{sub}",
                        registryKeyPath: $@"HKLM\{notifyPath}\{sub}",
                        category: StartupCategory.Winlogon,
                        scope: StartupScope.System,
                        arch: "x64",
                        state: StartupState.Enabled));
                }
            }
        }
        catch { }

        foreach (var view in new[] { RegistryView.Registry64, RegistryView.Registry32 })
        {
            try
            {
                const string windowsKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Windows";
                using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, view);
                using var key = baseKey.OpenSubKey(windowsKey);
                if (key is null) continue;

                string? dlls = key.GetValue("AppInit_DLLs")?.ToString();
                if (string.IsNullOrWhiteSpace(dlls)) continue;

                bool loadEnabled = (key.GetValue("LoadAppInit_DLLs") as int?) == 1;
                string arch = view == RegistryView.Registry32 ? "x86" : "x64";

                results.Add(BuildEntry(
                    fileCache: fileCache,
                    id: $"AppInit::{arch}",
                    name: $"AppInit_DLLs ({arch})",
                    command: dlls!,
                    location: view == RegistryView.Registry32 ? $@"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows NT\CurrentVersion\Windows (32-bit)" : $@"HKLM\{windowsKey}",
                    registryKeyPath: view == RegistryView.Registry32 ? @"HKLM\SOFTWARE\WOW6432Node\Microsoft\Windows NT\CurrentVersion\Windows" : $@"HKLM\{windowsKey}",
                    category: StartupCategory.Winlogon,
                    scope: StartupScope.System,
                    arch: arch,
                    state: loadEnabled ? StartupState.Enabled : StartupState.Disabled));
            }
            catch { }
        }
    }

    // --- 7. Explorer & Browser Helper Hooks --------------------------------

    private static void ScanExplorerHooks(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        var paths = new (RegistryHive Hive, RegistryView View, string SubKey, StartupScope Scope, string Kind)[]
        {
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\ShellExecuteHooks", StartupScope.System, "ShellExecuteHook"),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\ShellServiceObjectDelayLoad", StartupScope.System, "ShellServiceObjectDelayLoad"),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\SharedTaskScheduler", StartupScope.System, "SharedTaskScheduler"),
            (RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Browser Helper Objects", StartupScope.System, "BHO (x64)"),
            (RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\Browser Helper Objects", StartupScope.System, "BHO (x86)"),
        };

        Parallel.ForEach(paths, parallel, p =>
        {
            try
            {
                using var baseKey = RegistryKey.OpenBaseKey(p.Hive, p.View);
                using var key = baseKey.OpenSubKey(p.SubKey);
                if (key is null) return;

                string regPath = p.View == RegistryView.Registry32 && p.SubKey.StartsWith("SOFTWARE\\", StringComparison.OrdinalIgnoreCase) ? $@"HKLM\SOFTWARE\WOW6432Node\{p.SubKey.Substring("SOFTWARE\\".Length)}" : $@"HKLM\{p.SubKey}";

                if (p.Kind.StartsWith("BHO", StringComparison.Ordinal))
                {
                    foreach (var clsid in key.GetSubKeyNames())
                    {
                        var dll = ResolveClsidInprocServer(clsid, p.View);
                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"Hook::{p.Kind}::{clsid}",
                            name: $"{p.Kind}: {clsid}",
                            command: dll ?? clsid,
                            location: $@"{regPath}\{clsid}",
                            registryKeyPath: $@"{regPath}\{clsid}",
                            category: StartupCategory.ExplorerHook,
                            scope: p.Scope,
                            arch: p.View == RegistryView.Registry32 ? "x86" : "x64",
                            state: StartupState.Enabled));
                    }
                }
                else
                {
                    foreach (var valName in key.GetValueNames())
                    {
                        var val = key.GetValue(valName)?.ToString();
                        string? dll = ResolveClsidInprocServer(valName, p.View) ?? ResolveClsidInprocServer(val ?? "", p.View);
                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"Hook::{p.Kind}::{valName}",
                            name: $"{p.Kind}: {(string.IsNullOrWhiteSpace(val) ? valName : val)}",
                            command: dll ?? val ?? valName,
                            location: regPath,
                            registryKeyPath: regPath,
                            category: StartupCategory.ExplorerHook,
                            scope: p.Scope,
                            arch: "x64",
                            state: StartupState.Enabled));
                    }
                }
            }
            catch { }
        });
    }

    // --- 8. BootExecute & LSA Packages -------------------------------------

    private static void ScanBootExecuteAndLsa(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache)
    {
        try
        {
            const string smPath = @"SYSTEM\CurrentControlSet\Control\Session Manager";
            using var smKey = Registry.LocalMachine.OpenSubKey(smPath);
            if (smKey is not null)
            {
                foreach (var valName in new[] { "BootExecute", "SetupExecute", "Execute" })
                {
                    var items = smKey.GetValue(valName) as string[];
                    if (items is null) continue;
                    foreach (var item in items.Where(s => !string.IsNullOrWhiteSpace(s)))
                    {
                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"Boot::{valName}::{item}",
                            name: $"{valName}: {item}",
                            command: item,
                            location: $@"HKLM\{smPath}",
                            registryKeyPath: $@"HKLM\{smPath}",
                            category: StartupCategory.BootExecute,
                            scope: StartupScope.System,
                            arch: "x64",
                            state: StartupState.Enabled));
                    }
                }
            }
        }
        catch { }

        try
        {
            const string lsaPath = @"SYSTEM\CurrentControlSet\Control\Lsa";
            using var lsaKey = Registry.LocalMachine.OpenSubKey(lsaPath);
            if (lsaKey is not null)
            {
                foreach (var valName in new[] { "Authentication Packages", "Notification Packages", "Security Packages" })
                {
                    var items = lsaKey.GetValue(valName) as string[];
                    if (items is null) continue;
                    foreach (var item in items.Where(s => !string.IsNullOrWhiteSpace(s) && s != "\"\""))
                    {
                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"LSA::{valName}::{item}",
                            name: $"{valName}: {item}",
                            command: item,
                            location: $@"HKLM\{lsaPath}",
                            registryKeyPath: $@"HKLM\{lsaPath}",
                            category: StartupCategory.LsaAndNetwork,
                            scope: StartupScope.System,
                            arch: "x64",
                            state: StartupState.Enabled));
                    }
                }
            }
        }
        catch { }
    }

    // --- 9. IFEO Debuggers & Command Processor AutoRun ---------------------

    private static void ScanIfeoAndCommandProcessor(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        try
        {
            const string ifeoPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options";
            using var ifeoKey = Registry.LocalMachine.OpenSubKey(ifeoPath);
            if (ifeoKey is not null)
            {
                var exeNames = ifeoKey.GetSubKeyNames();
                Parallel.ForEach(exeNames, parallel, exeName =>
                {
                    try
                    {
                        using var subKey = Registry.LocalMachine.OpenSubKey($@"{ifeoPath}\{exeName}");
                        var debugger = subKey?.GetValue("Debugger")?.ToString();
                        if (string.IsNullOrWhiteSpace(debugger)) return;

                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"IFEO::{exeName}",
                            name: $"IFEO Debugger: {exeName}",
                            command: debugger!,
                            location: $@"HKLM\{ifeoPath}\{exeName}",
                            registryKeyPath: $@"HKLM\{ifeoPath}\{exeName}",
                            category: StartupCategory.ImageHijack,
                            scope: StartupScope.System,
                            arch: "x64",
                            state: StartupState.Enabled));
                    }
                    catch { }
                });
            }
        }
        catch { }

        foreach (var (hive, prefix, scope) in new[]
        {
            (RegistryHive.CurrentUser, "HKCU", StartupScope.CurrentUser),
            (RegistryHive.LocalMachine, "HKLM", StartupScope.AllUsers)
        })
        {
            try
            {
                const string cmdPath = @"Software\Microsoft\Command Processor";
                using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                using var key = baseKey.OpenSubKey(cmdPath);
                var autoRun = key?.GetValue("AutoRun")?.ToString();
                if (string.IsNullOrWhiteSpace(autoRun)) continue;

                results.Add(BuildEntry(
                    fileCache: fileCache,
                    id: $"CmdAutoRun::{prefix}",
                    name: $"Command Processor AutoRun ({prefix})",
                    command: autoRun!,
                    location: $@"{prefix}\{cmdPath}",
                    registryKeyPath: $@"{prefix}\{cmdPath}",
                    category: StartupCategory.CommandProcessor,
                    scope: scope,
                    arch: "x64",
                    state: StartupState.Enabled));
            }
            catch { }
        }
    }

    // --- 10. Print Monitors & Active Setup ---------------------------------

    private static void ScanPrintMonitorsAndActiveSetup(
        ConcurrentBag<StartupEntry> results,
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        ParallelOptions parallel)
    {
        try
        {
            const string pmPath = @"SYSTEM\CurrentControlSet\Control\Print\Monitors";
            using var pmKey = Registry.LocalMachine.OpenSubKey(pmPath);
            if (pmKey is not null)
            {
                var names = pmKey.GetSubKeyNames();
                Parallel.ForEach(names, parallel, name =>
                {
                    try
                    {
                        using var sub = Registry.LocalMachine.OpenSubKey($@"{pmPath}\{name}");
                        var driver = sub?.GetValue("Driver")?.ToString();
                        if (string.IsNullOrWhiteSpace(driver)) return;

                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"PrintMonitor::{name}",
                            name: $"Print Monitor: {name}",
                            command: driver!,
                            location: $@"HKLM\{pmPath}\{name}",
                            registryKeyPath: $@"HKLM\{pmPath}\{name}",
                            category: StartupCategory.LsaAndNetwork,
                            scope: StartupScope.System,
                            arch: "x64",
                            state: StartupState.Enabled));
                    }
                    catch { }
                });
            }
        }
        catch { }

        try
        {
            const string asPath = @"SOFTWARE\Microsoft\Active Setup\Installed Components";
            using var asKey = Registry.LocalMachine.OpenSubKey(asPath);
            if (asKey is not null)
            {
                var comps = asKey.GetSubKeyNames();
                Parallel.ForEach(comps, parallel, comp =>
                {
                    try
                    {
                        using var sub = Registry.LocalMachine.OpenSubKey($@"{asPath}\{comp}");
                        var stub = sub?.GetValue("StubPath")?.ToString()?.Trim();
                        if (!IsExecutableActiveSetupStub(stub)) return;

                        int? isInstalled = sub?.GetValue("IsInstalled") as int?;
                        var state = isInstalled == 0 ? StartupState.Disabled : StartupState.Enabled;
                        string label = sub?.GetValue(null)?.ToString() ?? comp;
                        if (string.IsNullOrWhiteSpace(label)) label = comp;
                        results.Add(BuildEntry(
                            fileCache: fileCache,
                            id: $"ActiveSetup::{comp}",
                            name: $"Active Setup: {label}",
                            command: stub!,
                            location: $@"HKLM\{asPath}\{comp}",
                            registryKeyPath: $@"HKLM\{asPath}\{comp}",
                            category: StartupCategory.Logon,
                            scope: StartupScope.AllUsers,
                            arch: "x64",
                            state: state,
                            detail: "Active Setup"));
                    }
                    catch { }
                });
            }
        }
        catch { }
    }

    // --- Status Control (Enable / Disable) ---------------------------------

    public static byte[] EncodeStartupApproved(bool enable, DateTime? timestampUtc = null)
    {
        var data = new byte[12];
        data[0] = enable ? (byte)0x02 : (byte)0x03;
        if (!enable)
        {
            long ft = (timestampUtc ?? DateTime.UtcNow).ToFileTimeUtc();
            Buffer.BlockCopy(BitConverter.GetBytes(ft), 0, data, 4, 8);
        }
        return data;
    }

    public static StartupToggleResult SetEnabled(StartupEntry entry, bool enable)
    {
        if (!entry.CanToggle)
            return new StartupToggleResult(false, entry.State, $"'{entry.Name}' is a protected OS hook and cannot be toggled directly.");

        try
        {
            switch (entry.Category)
            {
                case StartupCategory.Logon:
                {
                    if (string.IsNullOrWhiteSpace(entry.RegistryValueName))
                        return new StartupToggleResult(false, entry.State, "Missing registry value name.");

                    var hive = entry.Scope == StartupScope.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                    string approvedSubKey = entry.Is32BitView
                        ? @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32"
                        : @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

                    using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                    using var key = baseKey.CreateSubKey(approvedSubKey, writable: true);
                    if (key is null)
                        return new StartupToggleResult(false, entry.State, $"Unable to open {approvedSubKey} for writing.");

                    key.SetValue(entry.RegistryValueName, EncodeStartupApproved(enable), RegistryValueKind.Binary);
                    var next = enable ? StartupState.Enabled : StartupState.Disabled;
                    return new StartupToggleResult(true, next, $"{(enable ? "Enabled" : "Disabled")} '{entry.Name}'. Takes effect on next sign-in.");
                }

                case StartupCategory.StartupFolder:
                {
                    if (string.IsNullOrWhiteSpace(entry.RegistryValueName))
                        return new StartupToggleResult(false, entry.State, "Missing startup shortcut file name.");

                    var hive = entry.Scope == StartupScope.CurrentUser ? RegistryHive.CurrentUser : RegistryHive.LocalMachine;
                    const string approvedSubKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

                    using var baseKey = RegistryKey.OpenBaseKey(hive, RegistryView.Registry64);
                    using var key = baseKey.CreateSubKey(approvedSubKey, writable: true);
                    if (key is null)
                        return new StartupToggleResult(false, entry.State, $"Unable to open {approvedSubKey} for writing.");

                    key.SetValue(entry.RegistryValueName, EncodeStartupApproved(enable), RegistryValueKind.Binary);
                    var next = enable ? StartupState.Enabled : StartupState.Disabled;
                    return new StartupToggleResult(true, next, $"{(enable ? "Enabled" : "Disabled")} '{entry.Name}' in StartupApproved.");
                }

                case StartupCategory.StoreApp:
                {
                    if (string.IsNullOrWhiteSpace(entry.RegistryKeyPath))
                        return new StartupToggleResult(false, entry.State, "Missing Store App startup registry path.");

                    string subPath = entry.RegistryKeyPath!.StartsWith(@"HKCU\", StringComparison.OrdinalIgnoreCase)
                        ? entry.RegistryKeyPath.Substring(5)
                        : entry.RegistryKeyPath;

                    using var key = Registry.CurrentUser.OpenSubKey(subPath, writable: true);
                    if (key is null)
                        return new StartupToggleResult(false, entry.State, "Store App startup key not found.");

                    key.SetValue("State", enable ? 2 : 1, RegistryValueKind.DWord);
                    var next = enable ? StartupState.Enabled : StartupState.Disabled;
                    return new StartupToggleResult(true, next, $"{(enable ? "Enabled" : "Disabled")} Store app '{entry.Name}'.");
                }

                case StartupCategory.ScheduledTask:
                {
                    if (string.IsNullOrWhiteSpace(entry.RegistryValueName))
                        return new StartupToggleResult(false, entry.State, "Missing Scheduled Task path.");

                    var psi = new ProcessStartInfo
                    {
                        FileName = "schtasks.exe",
                        Arguments = $"/Change /TN \"{entry.RegistryValueName}\" {(enable ? "/ENABLE" : "/DISABLE")}",
                        UseShellExecute = false,
                        CreateNoWindow = true,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true
                    };

                    using var proc = Process.Start(psi);
                    if (proc is null)
                        return new StartupToggleResult(false, entry.State, "Failed to launch schtasks.exe.");

                    var outTask = proc.StandardOutput.ReadToEndAsync();
                    var errTask = proc.StandardError.ReadToEndAsync();
                    proc.WaitForExit(10000);
                    string err = errTask.GetAwaiter().GetResult().Trim();
                    _ = outTask.GetAwaiter().GetResult();

                    if (proc.ExitCode != 0)
                    {
                        bool needsAdmin = err.Contains("Access is denied", StringComparison.OrdinalIgnoreCase);
                        return new StartupToggleResult(false, entry.State, string.IsNullOrWhiteSpace(err) ? $"schtasks exited with code {proc.ExitCode}." : err, needsAdmin);
                    }

                    var next = enable ? StartupState.Enabled : StartupState.Disabled;
                    return new StartupToggleResult(true, next, $"{(enable ? "Enabled" : "Disabled")} scheduled task '{entry.Name}'.");
                }

                case StartupCategory.Service:
                {
                    if (string.IsNullOrWhiteSpace(entry.RegistryValueName))
                        return new StartupToggleResult(false, entry.State, "Missing Windows service name.");

                    using var key = Registry.LocalMachine.OpenSubKey($@"SYSTEM\CurrentControlSet\Services\{entry.RegistryValueName}", writable: true);
                    if (key is null)
                        return new StartupToggleResult(false, entry.State, "Service registry key not found.");

                    key.SetValue("Start", enable ? 2 : 4, RegistryValueKind.DWord);
                    var next = enable ? StartupState.Enabled : StartupState.Disabled;
                    return new StartupToggleResult(true, next, $"Set service '{entry.RegistryValueName}' startup type to {(enable ? "Automatic" : "Disabled")}.");
                }

                default:
                    return new StartupToggleResult(false, entry.State, "This startup category does not support direct toggling.");
            }
        }
        catch (UnauthorizedAccessException)
        {
            return new StartupToggleResult(false, entry.State, $"Administrator privileges are required to modify '{entry.Name}'. Restart FluentCleaner as Administrator.", RequiresElevation: true);
        }
        catch (System.Security.SecurityException)
        {
            return new StartupToggleResult(false, entry.State, $"Administrator privileges are required to modify '{entry.Name}'. Restart FluentCleaner as Administrator.", RequiresElevation: true);
        }
        catch (Exception ex)
        {
            return new StartupToggleResult(false, entry.State, ex.Message);
        }
    }

    // --- Helpers (Public for unit testing) ---------------------------------

    public static bool IsExecutableActiveSetupStub(string? stub)
    {
        if (string.IsNullOrWhiteSpace(stub)) return false;
        string trimmed = stub!.Trim();
        // Skip switch-only or 1-2 char flag tokens (e.g. "U", "/UserInstall") that Windows stores in StubPath
        if (trimmed.Length <= 2 || trimmed.StartsWith("/", StringComparison.Ordinal) || trimmed.StartsWith("-", StringComparison.Ordinal))
            return false;
        return true;
    }

    public static StartupState DecodeStartupApproved(byte[]? raw)
    {
        if (raw is null || raw.Length < 1) return StartupState.Enabled;
        return (raw[0] & 0x01) == 1 ? StartupState.Disabled : StartupState.Enabled;
    }

    private static readonly string[] KnownBinaryExtensions = [".exe", ".dll", ".sys", ".cpl", ".msc", ".bat", ".cmd", ".ps1", ".vbs"];

    public static string ExtractExecutablePath(string? command)
    {
        if (string.IsNullOrWhiteSpace(command)) return string.Empty;

        string s = Environment.ExpandEnvironmentVariables(command!.Trim());

        // Handle BootExecute "autocheck autochk *" -> resolve autochk.exe
        if (s.StartsWith("autocheck ", StringComparison.OrdinalIgnoreCase))
        {
            var parts = s.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length >= 2) s = parts[1];
        }

        // Strip NT device prefix ("\??\C:\...")
        if (s.StartsWith(@"\??\", StringComparison.Ordinal))
            s = s.Substring(4);

        if (s.StartsWith("\"", StringComparison.Ordinal))
        {
            int endQuote = s.IndexOf('"', 1);
            if (endQuote > 1) s = s.Substring(1, endQuote - 1);
        }
        else
        {
            int bestEnd = -1;
            foreach (var ext in KnownBinaryExtensions)
            {
                int idx = s.IndexOf(ext, StringComparison.OrdinalIgnoreCase);
                if (idx > 0)
                {
                    int end = idx + ext.Length;
                    if (end == s.Length || s[end] is ' ' or ',' or ';' or '\t')
                    {
                        if (bestEnd < 0 || end < bestEnd) bestEnd = end;
                    }
                }
            }

            if (bestEnd > 0)
            {
                s = s.Substring(0, bestEnd);
            }
            else
            {
                int spaceIdx = s.IndexOf(' ');
                if (spaceIdx > 0 && !File.Exists(s))
                    s = s.Substring(0, spaceIdx);
            }
        }

        s = s.Trim().TrimEnd(',', ';');

        if (s.StartsWith(@"\SystemRoot\", StringComparison.OrdinalIgnoreCase))
            s = Path.Combine(SystemRoot, s.Substring(@"\SystemRoot\".Length));
        else if (s.StartsWith(@"system32\", StringComparison.OrdinalIgnoreCase))
            s = Path.Combine(SystemRoot, s);
        else if (!Path.IsPathRooted(s) && !s.Contains('\\') && !s.Contains('/'))
        {
            string sysCandidate = Path.Combine(SystemRoot, "System32", s);
            string drvCandidate = Path.Combine(SystemRoot, "System32", "drivers", s);
            if (File.Exists(sysCandidate)) s = sysCandidate;
            else if (File.Exists(sysCandidate + ".exe")) s = sysCandidate + ".exe";
            else if (File.Exists(sysCandidate + ".dll")) s = sysCandidate + ".dll";
            else if (File.Exists(drvCandidate)) s = drvCandidate;
            else if (File.Exists(drvCandidate + ".sys")) s = drvCandidate + ".sys";
        }

        return s;
    }

    public static string? TryResolveLnkTarget(string lnkPath)
    {
        try
        {
            var data = File.ReadAllBytes(lnkPath);
            return ParseLnkLocalBasePath(data);
        }
        catch { return null; }
    }

    public static string? ParseLnkLocalBasePath(byte[] data)
    {
        if (data.Length < 76) return null;
        uint headerSize = BitConverter.ToUInt32(data, 0);
        if (headerSize != 0x4C) return null;

        uint flags = BitConverter.ToUInt32(data, 0x14);
        bool hasTargetIdList = (flags & 0x01) != 0;
        bool hasLinkInfo = (flags & 0x02) != 0;
        if (!hasLinkInfo) return null;

        int offset = 76;
        if (hasTargetIdList)
        {
            if (offset + 2 > data.Length) return null;
            ushort idListSize = BitConverter.ToUInt16(data, offset);
            offset += 2 + idListSize;
        }

        if (offset + 28 > data.Length) return null;
        uint linkInfoSize = BitConverter.ToUInt32(data, offset);
        uint linkInfoHeaderSize = BitConverter.ToUInt32(data, offset + 4);
        uint linkInfoFlags = BitConverter.ToUInt32(data, offset + 8);
        if ((linkInfoFlags & 0x01) == 0 || offset + linkInfoSize > data.Length) return null;

        // Audit Fix ST-007: Prefer UTF-16LE LocalBasePathUnicode when LinkInfoHeaderSize >= 0x24
        if (linkInfoHeaderSize >= 0x24 && offset + 36 <= data.Length)
        {
            uint unicodeBaseOffset = BitConverter.ToUInt32(data, offset + 28);
            int uStart = offset + (int)unicodeBaseOffset;
            if (uStart > offset && uStart + 2 <= data.Length)
            {
                int uEnd = uStart;
                while (uEnd + 1 < data.Length && (data[uEnd] != 0 || data[uEnd + 1] != 0))
                    uEnd += 2;
                if (uEnd > uStart)
                    return Encoding.Unicode.GetString(data, uStart, uEnd - uStart);
            }
        }

        uint localBasePathOffset = BitConverter.ToUInt32(data, offset + 16);
        int pathStart = offset + (int)localBasePathOffset;
        if (pathStart <= offset || pathStart >= data.Length) return null;

        int end = Array.IndexOf(data, (byte)0, pathStart);
        if (end <= pathStart) return null;
        return Encoding.GetEncoding("ISO-8859-1").GetString(data, pathStart, end - pathStart);
    }

    private static Dictionary<string, StartupState> ReadStartupApprovedMap(RegistryHive hive, RegistryView view, string subKey)
    {
        var map = new Dictionary<string, StartupState>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(hive, view);
            using var key = baseKey.OpenSubKey(subKey);
            if (key is null) return map;

            foreach (var name in key.GetValueNames())
            {
                if (key.GetValue(name) is byte[] bytes)
                    map[name] = DecodeStartupApproved(bytes);
            }
        }
        catch { }
        return map;
    }

    private static string? ResolveClsidInprocServer(string clsid, RegistryView view)
    {
        if (string.IsNullOrWhiteSpace(clsid) || !clsid.StartsWith("{", StringComparison.Ordinal)) return null;
        try
        {
            using var baseKey = RegistryKey.OpenBaseKey(RegistryHive.ClassesRoot, view);
            using var key = baseKey.OpenSubKey($@"CLSID\{clsid}\InprocServer32");
            return key?.GetValue(null)?.ToString();
        }
        catch { return null; }
    }

    private static StartupEntry BuildEntry(
        ConcurrentDictionary<string, (bool Exists, string Publisher, string Description)> fileCache,
        string id,
        string name,
        string command,
        string location,
        string? registryKeyPath,
        StartupCategory category,
        StartupScope scope,
        string arch,
        StartupState state,
        string? targetOverride = null,
        string? publisherOverride = null,
        string? descriptionOverride = null,
        string? detail = null,
        string? registryValueName = null,
        bool is32BitView = false,
        bool canToggle = false)
    {
        string target = ExtractExecutablePath(targetOverride ?? command);
        var meta = string.IsNullOrWhiteSpace(target)
            ? (Exists: false, Publisher: string.Empty, Description: string.Empty)
            : fileCache.GetOrAdd(target, static path =>
            {
                bool exists = File.Exists(path);
                if (!exists) return (false, string.Empty, string.Empty);
                try
                {
                    var fvi = FileVersionInfo.GetVersionInfo(path);
                    return (true, fvi.CompanyName ?? string.Empty, fvi.FileDescription ?? string.Empty);
                }
                catch
                {
                    return (true, string.Empty, string.Empty);
                }
            });

        string publisher = !string.IsNullOrWhiteSpace(publisherOverride) ? publisherOverride! : meta.Publisher;
        string description = !string.IsNullOrWhiteSpace(descriptionOverride) ? descriptionOverride! : meta.Description;

        return new StartupEntry(
            Id: id,
            Name: name,
            Command: command,
            TargetPath: target,
            Publisher: publisher,
            Description: description,
            Location: location,
            RegistryKeyPath: registryKeyPath,
            Category: category,
            Scope: scope,
            Architecture: arch,
            State: state,
            FileExists: meta.Exists,
            Detail: detail,
            RegistryValueName: registryValueName,
            Is32BitView: is32BitView,
            CanToggle: canToggle);
    }
}
