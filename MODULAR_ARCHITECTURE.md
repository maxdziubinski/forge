# Forge architecture

## Decision

Forge retains the original .NET cryptography library and WPF workspaces. Its test vectors, password protections and authenticated file format remain shared between editions.

WPF hosts the suite and five workspace editions. A Windows Forms application context hosts Monitor, allowing its win-x64 publish to omit PresentationFramework, WPF tool controls and all workspace libraries. A small shared Windows Forms editor supplies the same appearance settings to both renderers. This adds the Forms runtime to WPF self-contained packages. The editor is created only when requested. Compare [Microsoft's supported Windows releases](https://learn.microsoft.com/en-us/dotnet/core/install/windows) with the lifecycle of the target OS before deployment. Tests here ran on Windows 10 build 19044.

## Dependency direction

| Project | Responsibilities | Project dependencies |
| --- | --- | --- |
| Core | Launch parser, immutable tool descriptions and versioned settings store | None |
| Appearance | Theme model, typed import, palette and editor | Core |
| UI | WPF contracts, theme dictionary, common editors and cancellable workbench | Appearance |
| Shell | Tabs, menu or sidebar, command palette, module activation and preferences | UI |
| CryptoToolkit | Forge.Crypto workspace factory and controllers | UI, CryptoToolkit.Core |
| CryptoToolkit.Core | Digest, encoding, password, PGP, AEAD and stream services | No other Forge project |
| Telemetry | Read-only Windows PDH, memory, storage, DXGI and WDDM bindings | None |
| Monitor | Monitoring worker, history, recorder, thresholds, session and displays | Appearance, Telemetry |
| System | Inventory commands and a live sensor view | UI, Telemetry |
| Network, Developer, Files | Each owns its controls, operations and registrations | UI |

No module references another edition. Package references and their locks live with the modules that need them. Tests live outside the published projects. Crypto retains a dedicated core test project. The other modules share the Forge.Tests runner with separate suites and real filesystem, parser and lifecycle checks. The graph test validates permitted references and packages, launch routes and ID uniqueness.

## Composition

1. The build resolves a closed list of first-party modules. It writes a host project under artifacts for the edition. The project links src/Host/Program.cs, selected project references, the application manifest, an edition icon and the corresponding embedded tools.json catalogues.
2. The host reads those small descriptions without constructing any tool. Launch rejects uninstalled modules, unknown tool IDs and inappropriate mode arguments. The two non-inlined entry methods isolate JIT loading of the Windows Forms and WPF paths.
3. The WPF shell loads the selected first-party assembly by its compiled catalogue name, discovers its single IModule and asks it for a view. There is no path-based plugin loading. The view and input survive tab switches. Closing the tab discards it. Closing a window requests cancellation before exit. Assemblies remain loaded for the process lifetime.
4. A fresh module or tool window launches the same executable as an independent process. Pop-out never copies inputs across processes. A Monitor request bypasses the WPF shell entirely.
5. The Monitor host acquires a per-user, per-Windows-session mutex. Subsequent launches use named event handles for five fixed mode requests and then exit. Only the first process owns the sampler. It also chooses the active settings location, including when mixing portable editions. Events can coalesce identical simultaneous requests. Tray is an explicit keep-alive, with Exit monitor in its menu.
6. The background worker owns sensor handles. It posts at most one pending update, shares a sample across all monitor views, and writes optional CSV in the worker. Values are sampled together. A bounded history feeds graphs and statistics. The System view separately uses the low-level reader while visible. It does not start the Monitor application or access its alerts or logs.
7. Monitor owns one overlay per session. It uses the compact view's selection and formatting helpers, draws directly on a layered window and requests topmost placement without activation on foreground changes. Its tray controls remain available after the dashboard closes. Sensor providers mark fixed capacities so history and graphing can skip them independently of display names.

## Settings and privacy

Files use a Version and Value envelope. Preferences, window geometry, appearance, monitor options and benign last-action selections have separate keys. Writes stage a new file and replace the previous document with a backup. Existing unreadable and unknown-version documents are protected against automatic replacement. The reader supports a version-zero migration callback. To extend the schema, add an explicit migration and a fixture before accepting a new version. Two concurrent editors of the same file can still race. There is no cross-process live settings bus.

Tool input, secrets and decrypted text stay outside the settings model. No automatic crash report or remote diagnostics are configured. A local CSV opt-in records hardware sensor names, units, UTC times and numbers. Explicit file exports and rename records are user data. They are never inputs to the package builder.

## Release boundaries

Each publish starts in a new staging folder. The builder checks actual managed assemblies, UI runtime, sensor and exclusive dependency files before generating the report and ZIP. The install script consumes a selected release. It does not switch functionality by editing an installed manifest. Changes in module selection replace the complete owned payload, preserving separate settings.
