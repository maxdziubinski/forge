# Command line and shortcuts

[Handbook](README.md) · [Editions](Modules.md)

Run from the extracted folder. Use lowercase switches and IDs. These are GUI launch commands. They do not take passwords, file contents or targets.

```powershell
.\Forge.exe
.\Forge.exe --crypto
.\Forge.exe --developer
.\Forge.exe --network
.\Forge.exe --files
.\Forge.exe --system
.\Forge.exe --monitor
.\Forge.exe --monitor --overlay
.\Forge.exe --tool subnet-calculator
.\Forge.exe --tool hash-generator --portable
& '.\Forge Monitor.exe' --compact
& '.\Forge Crypto.exe' --reset-theme --portable
```

Choose one module **or** `--tool ID`. Use one display switch after `--monitor` or directly in standalone Monitor. Choices are `--dashboard`, `--compact`, `--widget`, `--overlay` and `--tray`. Without a mode Monitor uses its startup preference. `--portable` selects Settings beside the executable. `--reset-theme` moves appearance.json to a backup and starts with defaults. Close existing sessions first.

## Tool IDs

| Group | Valid IDs |
|---|---|
| Monitor | `monitor` |
| Crypto | `hash-generator`, `encoding`, `encryption`, `pgp`, `passwords`, `utilities`, `inspect` |
| Developer | `structured-data`, `regex`, `text-tools`, `convert`, `generate`, `qr`, `markdown`, `cron`, `colour` |
| Network | `subnet-calculator`, `diagnostics`, `port-reference`, `mac-lookup` |
| Files | `folder-analysis`, `file-inspector`, `split-join`, `image-tools`, `pdf`, `rename` |
| System | `system-info`, `task-viewer`, `live-metrics` |

Only included tools work. Unknown combinations show an error. The shell can open an individual tool in a new window with navigation collapsed. Press Ctrl+B to show it.
