# Upstream Sync Ledger (FluentCleaner <- builtbybel/FluentCleaner)

Last synced upstream SHA: `d6e38b8`
Upstream repo path: `UNSET`
Test command: `dotnet test FluentCleaner.Tests/FluentCleaner.Tests.csproj -c Release -p:Platform=x64 --nologo`
Test count pattern: `Passed:\s+(\d+)`
Source extensions: `.cs, .xaml, .csproj, .ini, .resw, .appxmanifest`
Structural files: `FluentCleaner/FluentCleaner.csproj, FluentCleaner/App.xaml.cs, FluentCleaner/MainWindow.xaml`
Docs to update: `Tasks.md, docs/UPSTREAM_DIVERGENCE_MAP.md`
Enforce LF: `yes`

Allowed Outcome: `PORT`, `REIMPLEMENT`, `LEARNING`, `ALREADY_PRESENT`, `NOT_APPLICABLE`, `NEEDS_DECISION` (use `-` while Status is PENDING)
Allowed Status: `PENDING`, `PLANNED`, `DONE`

Row rules:
- One row per upstream commit, oldest first. Never use the pipe character inside a cell. Separate files with commas.
- Local commit: the real commit SHA in this repo whose message contains the upstream short SHA (`-` for ALREADY_PRESENT and NOT_APPLICABLE).
- Evidence is machine-checked. Separate checks with semicolons. Needles are 6+ characters, copied from the upstream diff, with no pipes or semicolons.
  - `has:<local path>::<needle>` means the file contains the needle (required for ALREADY_PRESENT).
  - `absent:<needle>` means no local code contains the needle (required for NOT_APPLICABLE).
- Docs column: a doc path that was updated, or `none: <real reason>`.
- A committed DONE row is frozen. Only the human may change it.

| # | Upstream SHA | Purpose (problem solved) | Outcome | Status | Local commit | Local files | Evidence / Notes | Docs updated |
|---|---|---|---|---|---|---|---|---|
| 1 | `40729dc` | Update docs/index.html with release notes and tweets JSON | PORT | DONE | `7fc35d3` | docs/index.html, docs/tweets.json, docs/versions.json | has:docs/tweets.json::builtbybel | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 2 | `dcaf614` | Two-column layout for docs/index.html | PORT | DONE | `7fc35d3` | docs/index.html | has:docs/index.html::tweets | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 3 | `c9e2c21` | Store MSIX prep, AppPaths, PostCleanService, ResultLines, SettingsPage split, ReadOnly delete fix | REIMPLEMENT | DONE | `7fc35d3` | FluentCleaner/FluentCleaner.csproj, FluentCleaner/App.xaml.cs, FluentCleaner/AppInfo.cs, FluentCleaner/MainWindow.xaml, FluentCleaner/Services/AppPaths.cs, FluentCleaner/Services/PostCleanService.cs, FluentCleaner/Services/AppSettings.cs, FluentCleaner/Services/CleaningService.cs, FluentCleaner/Services/SilentRunner.cs, FluentCleaner/Plugins/Shared/PluginPaths.cs, FluentCleaner/ViewModels/CleanerCategoryViewModel.cs, FluentCleaner/ViewModels/CleanerPageViewModel.cs, FluentCleaner/Views/CleanerPage.xaml, FluentCleaner/Views/CleanerPage.xaml.cs, FluentCleaner/Views/SettingsPage.xaml, FluentCleaner/Views/SettingsPage.xaml.cs, FluentCleaner/Views/Settings/CookiesSettingsView.xaml, FluentCleaner/Views/Settings/CookiesSettingsView.xaml.cs | has:FluentCleaner/Services/AppPaths.cs::IsPackaged | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 4 | `dac458a` | Winapp2 browser safety fixes, add Winsys2.ini, remove Winappx.ini | PORT | DONE | `7fc35d3` | Winapp2.ini, Winsys2.ini | has:Winsys2.ini::VolumeCache | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 5 | `62b90d1` | Add Winsys.ini for Windows Disk Cleanup VolumeCaches rules | PORT | DONE | `7fc35d3` | Winsys.ini | has:Winsys.ini::Previous Installations | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 6 | `67725c8` | Add WinSysCleaner VolumeCaches COM engine and AppChannel in Core | PORT | DONE | `7fc35d3` | FluentCleaner.Core/AppChannel.cs, FluentCleaner.Core/Models/CleanerEntry.cs, FluentCleaner.Core/Services/CategoryResolver.cs, FluentCleaner.Core/Services/CustomEntryService.cs, FluentCleaner.Core/Services/WinSysCleaner.cs, FluentCleaner.Core/Services/Winapp2Parser.cs | has:FluentCleaner.Core/Services/WinSysCleaner.cs::StrategyBasedComWrappers | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 7 | `97b78fe` | Add /switch CCleaner migration landing page | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::CCleaner | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 8 | `9bbffe1` | Refine /switch page copy | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::FluentCleaner | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 9 | `e91ab5f` | Add /switch link to README.md | PORT | DONE | `7fc35d3` | README.md | has:README.md::switch | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 10 | `bb2a0cc` | Update /switch page layout | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::FluentCleaner | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 11 | `bfceef9` | Update /switch orb layout | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::FluentCleaner | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 12 | `c12aafa` | Finalize /switch page | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::FluentCleaner | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 13 | `a4972d4` | Add Store and ZIP CTA to /switch page | PORT | DONE | `7fc35d3` | docs/switch.html | has:docs/switch.html::9N7FRSWZ400T | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 14 | `1d3349b` | Add Microsoft Store listing link to README.md | PORT | DONE | `7fc35d3` | README.md | has:README.md::9N7FRSWZ400T | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 15 | `f24804f` | Merge builtbybel:main into upstream-mirror | PORT | DONE | `7fc35d3` | README.md | has:README.md::9N7FRSWZ400T | docs/UPSTREAM_DIVERGENCE_MAP.md |
| 16 | `669069a` | Spanish localization update for FluentCleaner 26.12.02 | PORT | DONE | `16bb1b0` | FluentCleaner/Strings/es-ES/Resources.resw | has:FluentCleaner/Strings/es-ES/Resources.resw::Damián Roig | docs/UPSTREAM_SYNC_LEDGER.md |
| 17 | `fdee45c` | Fix typo in Spanish exclusions description | PORT | DONE | `16bb1b0` | FluentCleaner/Strings/es-ES/Resources.resw | has:FluentCleaner/Strings/es-ES/Resources.resw::Exclusiones | docs/UPSTREAM_SYNC_LEDGER.md |
| 18 | `7cd469d` | Merge PR #271 Spanish translation for 26.12.02 | PORT | DONE | `16bb1b0` | FluentCleaner/Strings/es-ES/Resources.resw | has:FluentCleaner/Strings/es-ES/Resources.resw::Exclusiones | docs/UPSTREAM_SYNC_LEDGER.md |
| 19 | `45b1b5e` | Simplify README download section | PORT | DONE | `16bb1b0` | README.md | has:README.md::9N7FRSWZ400T | docs/UPSTREAM_SYNC_LEDGER.md |
| 20 | `f42c978` | Update README NativeAOT download size (6 MB) | PORT | DONE | `16bb1b0` | README.md | has:README.md::6 MB | docs/UPSTREAM_SYNC_LEDGER.md |
| 21 | `9a0045d` | Spanish localization update for Classic 1.21.302 | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/es.json | has:FluentCleaner.Classic/Localization/es.json::Damián Roig | docs/UPSTREAM_SYNC_LEDGER.md |
| 22 | `773cf44` | Empty Spanish Classic 1.21.302 commit | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/es.json | empty upstream commit merged via 9c77509 | docs/UPSTREAM_SYNC_LEDGER.md |
| 23 | `e9ddad0` | Document the four rule databases in README | PORT | DONE | `16bb1b0` | README.md | has:README.md::Winsys2.ini | docs/UPSTREAM_SYNC_LEDGER.md |
| 24 | `c37ebf6` | Merge main into Spanish-Translation-FCClassic.1.21.302 | PORT | DONE | `16bb1b0` | README.md | has:README.md::Winsys2.ini | docs/UPSTREAM_SYNC_LEDGER.md |
| 25 | `db2099e` | Update Lithuanian translation (Classic and Modern) | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/lt.json, FluentCleaner/Strings/lt-LT/Resources.resw | has:FluentCleaner/Strings/lt-LT/Resources.resw::Išvalyti | docs/UPSTREAM_SYNC_LEDGER.md |
| 26 | `ce35a68` | Merge PR #283 Lithuanian translation | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/lt.json, FluentCleaner/Strings/lt-LT/Resources.resw | has:FluentCleaner/Strings/lt-LT/Resources.resw::Išvalyti | docs/UPSTREAM_SYNC_LEDGER.md |
| 27 | `9c77509` | Merge PR #282 Spanish Classic 1.21.302 | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/es.json | has:FluentCleaner.Classic/Localization/es.json::Damián Roig | docs/UPSTREAM_SYNC_LEDGER.md |
| 28 | `85ed8a4` | Release 26.12.04 / Classic 1.22.312: Store Update Cleanup guard, DetectionService, UpdateNotice | REIMPLEMENT | DONE | `16bb1b0` | FluentCleaner.Core/Services/DetectionService.cs, FluentCleaner.Core/Services/WinSysCleaner.cs, FluentCleaner/FluentCleaner.csproj, FluentCleaner/Package.appxmanifest, FluentCleaner/Services/AppSettings.cs, FluentCleaner/ViewModels/CleanerPageViewModel.cs, FluentCleaner/Views/CleanerPage.xaml, README.md, Winapp2.ini, version.txt | has:FluentCleaner.Core/Services/WinSysCleaner.cs::NotInPackage | docs/UPSTREAM_SYNC_LEDGER.md |
| 29 | `7fc5e37` | Update docs/tweets.json and docs/versions.json for 26.12.04 | PORT | DONE | `16bb1b0` | docs/tweets.json, docs/versions.json | has:docs/versions.json::26.12.04 | docs/UPSTREAM_SYNC_LEDGER.md |
| 30 | `07711c9` | Sync Indonesian Classic localization for v1.22.312 | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/id.json | has:FluentCleaner.Classic/Localization/id.json::1.22.312 | docs/UPSTREAM_SYNC_LEDGER.md |
| 31 | `b2b2d4a` | Sync README_ID.md with latest README.md | PORT | DONE | `16bb1b0` | README_ID.md | has:README_ID.md::9N7FRSWZ400T | docs/UPSTREAM_SYNC_LEDGER.md |
| 32 | `03bde41` | Merge PR #288 README_ID.md sync | PORT | DONE | `16bb1b0` | README_ID.md | has:README_ID.md::9N7FRSWZ400T | docs/UPSTREAM_SYNC_LEDGER.md |
| 33 | `f667ab8` | Merge PR #287 Indonesian Classic 1.22.312 | PORT | DONE | `16bb1b0` | FluentCleaner.Classic/Localization/id.json | has:FluentCleaner.Classic/Localization/id.json::1.22.312 | docs/UPSTREAM_SYNC_LEDGER.md |
| 34 | `425b429` | Indonesian Modern WinUI and Tweaks localization for v26.12.02 | PORT | DONE | `78c7b88` | FluentCleaner/Plugins/Tweaks/Lang/id-ID.ini, FluentCleaner/Strings/id-ID/Resources.resw | has:FluentCleaner/Plugins/Tweaks/Lang/id-ID.ini::Bersihkan | docs/UPSTREAM_SYNC_LEDGER.md |
| 35 | `5d6f354` | Merge PR #286 Indonesian Modern v26.12.02 | PORT | DONE | `78c7b88` | FluentCleaner/Plugins/Tweaks/Lang/id-ID.ini, FluentCleaner/Strings/id-ID/Resources.resw | has:FluentCleaner/Plugins/Tweaks/Lang/id-ID.ini::Bersihkan | docs/UPSTREAM_SYNC_LEDGER.md |
| 36 | `2563811` | New white-weasel Banner.png and README update | PORT | DONE | `78c7b88` | FluentCleaner/Assets/Banner.png, README.md | has:README.md::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 37 | `4ed59b7` | Update README Banner.png with ermine icons | PORT | DONE | `78c7b88` | FluentCleaner/Assets/Banner.png | has:README.md::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 38 | `4fe0f4c` | Website and app ermine icons, remove AppIconAlt and Store assets | PORT | DONE | `78c7b88` | FluentCleaner/Assets/AppIcon.ico, FluentCleaner/Assets/AppIcon.png, docs/assets/ermine.svg, docs/index.html, docs/privacy.html, docs/seed.html, docs/versions.json | has:docs/assets/ermine.svg::viewBox | docs/UPSTREAM_SYNC_LEDGER.md |
| 39 | `4412280` | Delete unused docs/assets/fluentcleaner.png | PORT | DONE | `78c7b88` | docs/assets/fluentcleaner.png | absent:fluentcleaner.png | docs/UPSTREAM_SYNC_LEDGER.md |
| 40 | `2891828` | Update docs/switch.html | PORT | DONE | `78c7b88` | docs/switch.html | has:docs/switch.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 41 | `4768820` | Add press kit with logos, icons, screenshots, and README links | PORT | DONE | `78c7b88` | docs/press/README.md, docs/index.html, README.md | has:docs/press/README.md::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 42 | `5822c65` | Remove unused GitHub workflows upstream (kept build.yml for FluentCleaner.Tests) | NOT_APPLICABLE | DONE | - | .github/workflows/build.yml | has:.github/workflows/build.yml::FluentCleaner.Tests | docs/UPSTREAM_SYNC_LEDGER.md |
| 43 | `5af0c93` | Update release.ps1 to preserve whatsNew box in versions.json | PORT | DONE | `78c7b88` | tools/release.ps1 | has:tools/release.ps1::whatsNew | docs/UPSTREAM_SYNC_LEDGER.md |
| 44 | `54a1aae` | Winapp2.ini Dropbox rule and two typos fixed | PORT | DONE | `78c7b88` | Winapp2.ini | has:Winapp2.ini::CrashReports | docs/UPSTREAM_SYNC_LEDGER.md |
| 45 | `6229bf4` | Add Store build, asset, and test scripts to tools | PORT | DONE | `78c7b88` | tools/build-store.ps1, tools/make-store-assets.ps1, tools/test-store.ps1 | has:tools/build-store.ps1::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 46 | `1802daf` | Add codename Weasel for 26.12.06 in README.md | PORT | DONE | `78c7b88` | README.md | has:README.md::Weasel | docs/UPSTREAM_SYNC_LEDGER.md |
| 47 | `f73c89a` | Release 26.12.06 Weasel, new ermine icon, UI diet, Classic 1.23.330 | REIMPLEMENT | DONE | `c2fac22` | FluentCleaner/AppInfo.cs, FluentCleaner/FluentCleaner.csproj, FluentCleaner/MainWindow.xaml.cs, FluentCleaner/Services/AppLinks.cs, FluentCleaner.Core/Services/CategoryResolver.cs, FluentCleaner.Core/Services/WinSysCleaner.cs, FluentCleaner/Views/Settings/AboutSettingsPage.xaml, FluentCleaner/Views/Settings/AboutSettingsPage.xaml.cs, README.md, docs/versions.json, version.txt | has:FluentCleaner/AppInfo.cs::Weasel | docs/UPSTREAM_SYNC_LEDGER.md |
| 48 | `af207c2` | New landing page, quieter update check | PORT | DONE | `e0cf89f` | docs/index.html, docs/assets/app.png, docs/press/screenshot-modern.png | has:docs/index.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 49 | `2f6fa06` | New landing page screenshot follows theme, remove tweets.json | PORT | DONE | `e0cf89f` | docs/index.html, docs/assets/app-dark.jpg, docs/assets/app-light.jpg, docs/tweets.json | absent:tweets.json | docs/UPSTREAM_SYNC_LEDGER.md |
| 50 | `c7145a7` | New landing page dark/light screenshots | PORT | DONE | `e0cf89f` | docs/index.html | has:docs/index.html::app-dark.jpg | docs/UPSTREAM_SYNC_LEDGER.md |
| 51 | `777a511` | Landing page What it does glass cards over orb | PORT | DONE | `e0cf89f` | docs/index.html | has:docs/index.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 52 | `4e0cce2` | Landing page What it does solar system | PORT | DONE | `e0cf89f` | docs/index.html | has:docs/index.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 53 | `16272f2` | New landing page real screenshots, live stars | PORT | DONE | `e0cf89f` | docs/index.html | has:docs/index.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 54 | `d936e6f` | New downloads, store + zip equal, fits your PC hint | PORT | DONE | `e0cf89f` | docs/index.html | has:docs/index.html::FluentCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 55 | `a26700c` | Winapp2: 21 new developer tool rules (JetBrains, Playwright, Flutter, Bun, Deno, Kiro, Trae, Qoder) | PORT | DONE | `2c09460` | Winapp2.ini | has:Winapp2.ini::Playwright | docs/UPSTREAM_SYNC_LEDGER.md |
| 56 | `906a25b` | Add Vietnamese translation for Modern, Classic and Tweaks | PORT | DONE | `2c09460` | FluentCleaner.Classic/Localization/vi.json, FluentCleaner/Plugins/Tweaks/Lang/vi-VN.ini, FluentCleaner/Strings/vi-VN/Resources.resw | has:FluentCleaner/Strings/vi-VN/Resources.resw::Dọn dẹp | docs/UPSTREAM_SYNC_LEDGER.md |
| 57 | `062f2cd` | Merge PR #293 Vietnamese translation | PORT | DONE | `2c09460` | FluentCleaner.Classic/Localization/vi.json | has:FluentCleaner.Classic/Localization/vi.json::Main_NavCleaner | docs/UPSTREAM_SYNC_LEDGER.md |
| 58 | `66030de` | Fix hidden top result (results list refill instead of Move) plus comment cleanup | REIMPLEMENT | DONE | `6ca84e3` | FluentCleaner.Core/Services/CategoryResolver.cs | has:FluentCleaner/ViewModels/CleanerPageViewModel.cs::refill instead of Move; sort fix plus AppSettings, CleaningService and ScanResult wording are in 20a43b8; XAML warning-flyout and folder-wrap comments and the CleanerCategoryViewModel brush-cache comment have no counterpart (elements removed by our UI) | docs/UPSTREAM_SYNC_LEDGER.md |
| 59 | `eb6b7d8` | README numbers table and MainWindow search flyout | PORT | DONE | `2c09460` | README.md, FluentCleaner/MainWindow.xaml, FluentCleaner/MainWindow.xaml.cs | has:FluentCleaner/MainWindow.xaml::SearchFlyout | docs/UPSTREAM_SYNC_LEDGER.md |
| 60 | `1e7a72c` | Add Vietnamese README (README_VI.md) | PORT | DONE | `2c09460` | README_VI.md, README.md, README_ID.md, README_PL.md | has:README_VI.md::Tiếng Việt | docs/UPSTREAM_SYNC_LEDGER.md |
| 61 | `d6e38b8` | Merge PR #295 Vietnamese README | PORT | DONE | `2c09460` | README.md | has:README.md::README_VI.md | docs/UPSTREAM_SYNC_LEDGER.md |
