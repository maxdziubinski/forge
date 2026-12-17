# Installing and updating Forge

[Handbook](README.md) · [Compare editions](Modules.md) · [First steps](Getting-Started.md)

## Requirements

Use a Windows x64 PC. Local release checks used Windows 10 IoT Enterprise LTSC 2021, build 19044. Windows 11 x64 is a target pending separate testing. Other Windows versions, Windows on Arm, x86 and non-Windows platforms are unverified. Ordinary use runs as the current user. Some counters and inventory queries depend on permissions or hardware support.

## Downloads

[Choose a ZIP](../README.md#editions). For all tools choose **Forge-Full-x64.zip**. For monitoring alone choose **Forge-Monitor-x64.zip**. Every public ZIP contains the desktop runtime and matching libraries. The automatic GitHub source archives require a build before use.

## Check the archive

Download **SHA256SUMS.txt** from the same release. In PowerShell, open the download directory and run the following, changing the filename if needed.

```powershell
Get-FileHash -Algorithm SHA256 -LiteralPath '.\Forge-Full-x64.zip'
Select-String -SimpleMatch 'Forge-Full-x64.zip' .\SHA256SUMS.txt
```

Compare all 64 hex digits. A mismatch means stop. Recheck the version and download source. A checksum from the same location can detect corruption but cannot independently authenticate the publisher.

The executables are unsigned. Windows may warn about an unknown publisher or reputation. Check the repository address, release, file hash and local security scan. If Windows blocks the file or you have doubts, leave it blocked and ask your administrator. Keep SmartScreen, antivirus and other protections on.

## Run from a folder

1. Use **Extract All** into a new folder you control. Leave the DLLs and JSON files beside the executable.
2. Open **Forge.exe** for Full or **Forge Monitor.exe**, **Forge Crypto.exe**, etc. for a standalone. Full opens its catalogue on first launch. A standalone opens its own workspace.
3. To make a shortcut, right-click the executable and use **Send to → Desktop (create shortcut)**. Open shortcut properties and append [launch arguments](Command-Line.md) after the closing quote.
4. For portable preferences add `--portable` to the shortcut or create an empty `portable.flag` beside the executable. The folder must be writable. Without this option even a ZIP install saves preferences in `%LOCALAPPDATA%\Forge`.

## Optional per-user installation from source

There is no Setup EXE or graphical installer. The source checkout includes a PowerShell 7 script managing **one** installation in `%LOCALAPPDATA%\Programs\Forge` and a Forge Start Menu group. It uses the build script's internal ZIP filenames. Run the following from a trusted checkout with the [build prerequisites](Building.md). Preview before making changes.

```powershell
.\build.ps1 -Edition Full
.\install.ps1 -Edition Full -WhatIf
.\install.ps1 -Edition Full -DesktopShortcut -MonitorStartup
```

For a standalone substitute Monitor or another edition in the build and install commands. For a custom installation use `.\install.ps1 -Edition Custom -Modules Monitor,Network`. This compiles the requested combination and requires the SDK. MonitorStartup is optional and requires Monitor. DesktopShortcut is optional too. Re-running the installer replaces the selected set and removes obsolete managed shortcuts. Repeat the desired flags each time. Keep personal files and portable settings outside managed installations. The installer checks the local ZIP against the build index, then checks the extracted inventory against its report. These local files must all come from a trusted checkout. Avoid links and junctions. An interrupted shortcut update can require a rerun. Inspect any leftover staging or prior folders before removing them.

## Updates, removal and recovery

* **ZIP** — exit every window and Monitor from the tray. Verify the new ZIP and extract into a different folder. For portable preferences, copy your `Settings` folder and `portable.flag` to the new location after reviewing any private logs there. Check the updated app before retiring the old folder or changing shortcuts. To remove it, first save personal outputs and portable preferences, then remove the extracted folder and shortcuts.
* **Script** — build the updated edition, then rerun the installer. Close Forge before changing editions. Run `.\install.ps1 -Uninstall` from the checkout to remove recognised files and shortcuts. Unexpected changes stop removal. Review those files before retrying.
* **Settings** — preferences persist independently. Close all Forge processes and rename the active settings folder to keep a backup before resetting. For appearance only use `--reset-theme` with the same storage mode. Back up any keys and exported files independently. Closing a key session discards unexported keys.
