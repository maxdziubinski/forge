# Changelog

## Forge 1.1.5 — local release candidate

* Added public ZIP validation, checksums, documentation and a reproducible screenshot workflow. Removed local compiler symbol paths from release builds and stabilised the Windows x64 lock files.
* Updated YamlDotNet to 18.1.1, refreshed dependency locks and strengthened local package checks.
* Added signing-subkey checks and clearer trust labels, masked generated credentials and raised desktop password cost minimums. Existing supported encrypted files remain readable.
* Improved file staging, split-part checks, sensor CSV quoting and privacy of example captures.
* Require .NET 10.0.16 or newer servicing packs in self-contained builds.
* Fixed direct `--dashboard` in standalone Monitor. The existing `--monitor --dashboard` remains available.

* Added incremental single-edition builds, scoped cleanup and release size checks. Verified replacements retire old payloads and retain portable preferences. Package checks now clear their own temporary copies.

## Forge 1.1.4 preview

* Monitor previews overlay placement, opacity, size, sensor selection and other display settings live. Save keeps the edits. Cancel or closing the dialogue restores the previous view.

## Forge 1.1.3 preview

* Added up/down arrows to all numeric Monitor settings. Choices retain dropdowns, switches use checkboxes and graph and sensor colours have a mouse picker.
* System inventory and Processes & services take a timestamped snapshot on first open and when the selected action changes. Run takes another snapshot. Switching tabs preserves the current result.
* Added a bottom-right resize grip to multiline output fields across Forge. Drag to resize, double-click to restore the original dimensions, or use the arrow keys and Home with the grip focused.

## Forge 1.1.2 preview

* Added a borderless click-through overlay sharing Compact's sensors, theme and monitoring session. Choose the display, corner, offsets, size, width and opacity. Toggle from Monitor or the tray, or launch with `--monitor --overlay`.
* Removed capacity graphs and redundant statistics for fixed drives, physical RAM and dedicated GPU memory. Usage graphs remain available.
* Fixed low-contrast category headings and help text in dark Monitor preferences.

## Forge 1.1.1 preview

* Fixed the Monitor drawing exception and red crosses when opening Appearance or applying a theme that reuses the same fonts. The dashboard, compact window and widget keep their in-use fonts until the controls have switched to replacements.
* Added regression testing for live previews across multiple open Monitor windows, including colour-only changes, Apply, Cancel, reopening Appearance and updating monitor preferences.

## Forge 1.1.0 preview

* Converted the original six WPF CryptoToolkit workspaces into Forge views. Preserved the authenticated file format, PGP and password services. Added BLAKE3, Base58, JWT and X.509 inspection.
* Added six independently distributable modules, explicit composition, lazy tool activation, custom selection, portable win-x64 ZIPs, CLI launch modes and a per-user PowerShell installation flow.
* Added a separate read-only Monitor host with shared sampling, compact, dashboard, tray and widget modes, optional CSV, history, alerts and an optional external LibreHardwareMonitor reader.
* Added Network, Developer, Files and System commands, including safe file creation, duplicate verification, reversible prefix renaming, image copies and PDF page operations.
* Added six styles, independent schemes, live appearance preview, overrides, bounded JSON interchange and theme recovery.
* Added package, lifecycle, installer and visual tests and local release measurements.

## CryptoToolkit 1.0.0

The original Windows cryptography toolkit preceded the modular suite.
