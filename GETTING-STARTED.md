# Welcome to Forge

These applications are unsigned. Before extracting, run `Get-FileHash -Algorithm SHA256 -LiteralPath .\Forge-Full-x64.zip` in PowerShell with your chosen ZIP name. Compare all 64 digits to the matching release entry in SHA256SUMS.txt. Stop on a mismatch or Windows block. A hash alone cannot confirm a publisher.

1. Extract the entire ZIP to a new folder. Keep the executable beside its DLLs.
2. Open Forge.exe or the Forge application named for your edition. This Windows x64 package includes its runtime. No setup or account is needed.
3. In the suite, press Ctrl+K to find a tool. In Monitor, open Settings to choose readings or switch to Compact. Exit from the tray if monitoring continues in the background.

Windows uses your local application data folder under Forge for preferences. Launch with --portable from a writable folder to keep settings in a neighbouring Settings directory. The --reset-theme option backs up appearance settings and restores defaults. Use the same storage mode when resetting.

Use a copy of important files. Back up keys separately before closing OpenPGP. Verify the ZIP against the release checksums before opening it. These builds are unsigned. Keep Windows security protections enabled.

Network diagnostics contact resolvers and targets on request. File shares, optional providers and clipboard tools have separate privacy implications. Clear secrets and close sensitive tabs after use. Work in a trusted folder because interrupted saves can leave temporary data.

Read the repository's docs directory for worked examples. See build-report.json for this edition's modules and THIRD-PARTY-NOTICES.md for credits.
