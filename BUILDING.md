# Building and running Forge

Use Windows x64, PowerShell 7 and the .NET 10 SDK with Windows Desktop targeting support. The build uses .tools/dotnet when present and otherwise uses dotnet on PATH. Use a fully patched SDK. Self-contained builds require at least the runtime patch in Directory.Build.props and accept a newer bundled patch. The first restore needs NuGet or a populated local cache. Run commands from the repository root.

## Everyday development

Build the edition you are working on. This uses the shared SDK, package cache and incremental Debug outputs. It leaves release folders and ZIPs alone. Run in the same PowerShell session so the app can find the local desktop runtime.

```powershell
.\build.ps1 -Dev -Edition Monitor -Offline
& '.\artifacts\Monitor\bin\Debug\net10.0-windows\Forge Monitor.exe'
.\build.ps1 -Dev -Edition Full
.\artifacts\Full\bin\Debug\net10.0-windows\Forge.exe
.\build.ps1 -Dev -Edition Custom -Modules Monitor,Crypto,Network
```

Omit `-Offline` for the first restore. Use `-Configuration Release` for an optimised development build. `-Dev` refuses `All`. The restore and test commands below work without publishing any applications.

## Publish for distribution

```powershell
.\build.ps1 -Edition Full
.\build.ps1 -Edition Monitor
.\build.ps1 -Edition Crypto
.\build.ps1 -Edition Network
.\build.ps1 -Edition Developer
.\build.ps1 -Edition Files
.\build.ps1 -Edition System
.\build.ps1 -Edition Custom -Modules Monitor,Crypto,Network
.\build.ps1 -Edition All
.\build.ps1 -Edition Crypto -Configuration Debug -FrameworkDependent -NoZip
.\build.ps1 -Edition Full -Clean -Offline
```

All builds Full and all six standalone editions. Run Custom separately with the desired selection. Release is the default. Output is under dist/Release/win-x64, with one folder per edition and a neighbouring ZIP. Framework-dependent output goes under framework and requires a compatible .NET 10 Desktop Runtime. Keep the executable with the rest of its folder. The version comes from Directory.Build.props.

Each build-report.json includes the selected modules, tools, dependency versions, payload bytes before the report and SHA-256 hashes for the published files. The host explicitly includes its inputs. Keep default file inclusion off. ZIP timestamps may vary.

Close running copies before updating them. Run one build at a time. Publication uses a fresh stage in `artifacts/<edition>`, removes loose PDBs, validates isolation and creates an optimally compressed ZIP before moving any portable data. The old folder must match its manifest or a verified legacy ZIP. An unknown or modified file blocks replacement. A legacy build without either manifest or matching ZIP must be moved aside manually first.

The old folder becomes a temporary rollback directory. The script moves Settings and portable.flag to the new folder, swaps in the ZIP and removes the verified previous payload and redundant runtime-specific host bin files. On a failed swap it attempts to restore the old release. After an interruption, inspect stage, rollback and pending.zip under the edition's artifacts folder before retrying. Recover any personal files first. Repeated failed builds do not create extra timestamped folders.

NoZip leaves a previous ZIP intact. The editions.json index describes ZIP contents, so it can lag a folder updated with NoZip. Offline restricts restore to the cache and disables NuGet audit for that invocation. Run a connected restore with audit before public release. Clean invokes SDK clean for publications and a non-incremental build for development.

## Storage and cleanup

```powershell
.\clean.ps1 -DryRun -Verbose
.\clean.ps1 -Build
.\clean.ps1 -TestArtifacts
.\clean.ps1 -AllGenerated
.\packaging\Measure-Releases.ps1 | Format-Table Edition,ExeBytes,FolderBytes,ZipBytes
.\packaging\Measure-Releases.ps1 -Flavour framework
```

No arguments gives a dry run. Combine DryRun with either selector to preview a subset. Build removes recognised compiler outputs in named source and host projects. TestArtifacts covers test and QA compiler outputs plus named verification captures in artifacts/test-results. AllGenerated combines them. Run with builds and tests stopped. Unknown files, tracked paths, local SDK and package cache, settings, historical evidence, release folders, ZIPs, host project templates and icons stay in place. Linked paths are refused. Restore before using --no-restore after cleanup.

Measure-Releases checks existing folders and matching ZIPs, dependency isolation, file contents and checksums. A stale ZIP will fail this check. See [the release process](RELEASE.md) for the measured trade-offs.

## Launch examples

```powershell
Set-Location .\dist\Release\win-x64\Full
.\Forge.exe
.\Forge.exe --monitor
.\Forge.exe --monitor --compact
.\Forge.exe --monitor --overlay
.\Forge.exe --monitor --widget
.\Forge.exe --monitor --tray
.\Forge.exe --monitor --dashboard
.\Forge.exe --crypto
.\Forge.exe --network
.\Forge.exe --developer
.\Forge.exe --files
.\Forge.exe --system
.\Forge.exe --tool subnet-calculator
.\Forge.exe --tool hash-generator
.\Forge.exe --portable --reset-theme
```

Use `& '.\Forge Monitor.exe' --compact` or `& '.\Forge Monitor.exe' --overlay` inside the Monitor folder. Dashboard, compact, overlay, widget and tray share one sensor worker. Repeated overlay launches reuse the existing overlay. Use the tray menu to hide the overlay or close the worker. The first monitor host determines the settings root until exit. Close it before changing that root or resetting its appearance.

## Test commands

```powershell
. .\packaging\Environment.ps1
dotnet restore Forge.slnx -p:NuGetAuditMode=all
dotnet test Forge.slnx -c Release --no-restore
dotnet run --project tests/Visual -c Release --no-restore -- --monitor-appearance
dotnet run --project tests/Visual -c Release --no-restore -- --monitor-overlay
dotnet run --project tests/Visual -c Release --no-restore -- --snapshots
dotnet run --project tests/Visual -c Release --no-restore
.\build.ps1 -Edition All -Clean
.\build.ps1 -Edition Custom -Modules Monitor,Crypto,Network
.\tests\Packaged.ps1
.\tests\MonitorPackaged.ps1
.\tests\Tray.ps1
.\tests\Install.ps1
.\tests\Benchmark.ps1 -Seconds 300
```

Run UI checks on an interactive Windows desktop with other Forge Monitor sessions closed. Visual renders the same hash through each style, opens all catalogue workspaces and tests preview cancellation. Packaged extracts all eight ZIPs under artifacts/test-runs, launches the applications in portable mode and checks module isolation and window lifetime. The package test expects the example Custom selection. Install uses an isolated test root for shortcuts and application files. Benchmark uses the portable Monitor folder. GnuPG interoperability is optional and uses an isolated keyring. The original core tests accept CRYPTOTOOLKIT_GPG to override executable discovery.

MonitorPackaged uses Windows UI Automation to open Hardware monitor from the Full and Custom home screens and checks the standalone Monitor too. It applies a style, reopens Appearance and cancels another change. Screenshots replace the previous set in artifacts/test-results. Both package checks remove verified test copies on exit. A leftover test workspace blocks reuse until reviewed. The Visual option `--monitor-appearance` exercises repeated font and palette changes on three open displays and fails on WinForms paint exceptions.

The Visual option `--monitor-overlay` tests graph suppression, Monitor number controls, preference colours, placement, opacity, focus and click-through over a borderless test window. It writes captures to artifacts/test-results. Individual games require separate testing.

Use `--snapshots` to exercise all 13 System snapshot actions in a temporary settings folder. It checks automatic execution, tab retention, manual refresh, the last selected action, manual input tools and output resizing.

Tray starts the Full executable in portable tray mode. It checks that Monitor loads without the suite shell, that no application window is visible and that the message loop exits cleanly.

## Optional per-user installation

The PowerShell installer uses local release ZIPs. It manages one installation per user. Close Forge before changing the selection. Default locations are %LOCALAPPDATA%\Programs\Forge and a Forge Start Menu group. No elevation or service is needed. Preview with -WhatIf.

```powershell
.\install.ps1 -Edition Full -WhatIf
.\install.ps1 -Edition Full -DesktopShortcut -MonitorStartup
.\install.ps1 -Edition Crypto
.\install.ps1 -Edition Custom -Modules Monitor,Network -Offline
.\install.ps1 -Uninstall
```

Full and standalone install from existing ZIPs. Custom invokes the build and requires an SDK. Re-running with a different configuration updates the installed set and removes obsolete managed shortcuts. Repeat any wanted optional shortcut flags. Startup runs Monitor in the tray at sign-in. Uninstall preserves user preferences and refuses unrecognised or changed files. An interruption can leave a previous or staging directory beside the install. This is a script-based installer, without an MSI, Apps & Features entry or code signature. Only install locally built or independently verified archives.
