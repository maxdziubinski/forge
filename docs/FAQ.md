# Frequently asked questions

[Handbook](README.md)

**Which ZIP should I choose?** Full gives you all 30 tools. Choose a [standalone edition](Modules.md) if you only want one module.

**Why is Monitor over 100 MiB?** The self-contained folder includes Windows Forms and .NET. A [framework-dependent build](Building.md) is much smaller but needs a compatible desktop runtime.

**Does Forge send inputs anywhere?** There is no application telemetry or account. Diagnostics can send requests when run. Network file paths and operating-system services can also involve network access. Clipboard, exports, settings and optional logs have their own privacy implications.

**Does portable mean no trace?** No. Choose `--portable` for local preferences. Windows, backups and other software can still record activity. Keep sensitive inputs out of shared folders.

**Can the overlay appear over every game?** Exclusive fullscreen and protected surfaces can hide it. Try borderless windowed mode.

**Does the installer add new modules to a running copy?** No. A source build selects the modules. The optional script replaces a per-user installation. ZIP editions may coexist in separate folders.
