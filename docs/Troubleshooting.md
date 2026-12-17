# Troubleshooting

[Handbook](README.md) · [Security policy](../SECURITY.md)

| Symptom | Next check |
|---|---|
| Application will not start | Verify the checksum and extract every file into a fresh folder. Confirm Windows x64. Framework builds need the x64 .NET 10 Desktop Runtime. |
| Tool unavailable | Check build-report.json, exact [launch arguments](Command-Line.md) and the module list. Extract a complete matching edition. |
| Theme looks wrong | Check the module override and Windows high contrast. Exit all copies and use `--reset-theme` in the same storage mode. |
| Settings disappear | Confirm the selected folder is writable. Exit the first Monitor session before switching portable mode. |
| Compact seems stuck | Right-click for controls. Use Ctrl+Alt+F10 for widget click-through or toggle Overlay from the tray. |
| Missing temperature or GPU data | Check [sensor availability](Monitor.md). A driver or local provider may not expose the metric. |
| Output cannot be written | Check permissions, free space and existing names. Work on copies. Check for a leftover staging file after an interruption. |
| Cannot decrypt | Check the entire payload, encoding and password or key. Preserve the original. No recovery mechanism can replace a lost key. |
| Large input fails | Check the individual tool limits. Use file mode for supported streaming operations. |
| Installer refuses a change | Close all windows and tray sessions. Review unexpected additions and preserve them elsewhere. |

For a reproducible bug, include edition, version, Windows build, display scaling and a short synthetic example. Remove usernames, machine names, job details, tokens, keys and real file paths. Never attach a complete settings directory.
