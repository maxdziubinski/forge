<p align="center">
  <img src="docs/forge.svg" width="82" height="82" alt="Forge mark">
</p>

<h1 align="center">Forge</h1>

<p align="center"><strong>Thirty Windows tools. One workspace or six standalone apps.</strong></p>
<p align="center">
  <img src="docs/platform.svg" alt="Windows x64">
  <img src="docs/runtime.svg" alt=".NET 10">
  <img src="docs/format.svg" alt="Portable ZIP">
</p>

**[Download Forge for Windows x64][Full]** · [Installation](docs/Installation.md) · [Handbook](docs/README.md) · [Screenshots](docs/Screenshots.md) · [Report an issue][Issues]

Check a download, format JSON and plan a subnet in adjacent tabs. Keep a compact CPU and memory display open after you close the suite. Forge works locally, without an account.

[![The Forge hash generator running SHA-256 with JSON and subnet tools open beside it](docs/screenshots/hash.png)](docs/Screenshots.md)

## Editions

Choose **Full** if you switch between tasks. Each standalone uses the same tools and leaves out the other modules. All downloads include their Windows x64 runtime.

| Download | What you get | Guide |
|---|---|---|
| **[Full][Full]** | All six modules, searchable from one window | [First steps](docs/Getting-Started.md) |
| [Monitor][Monitor] | Live counters, history, compact display and overlay | [Monitor](docs/Monitor.md) |
| [Crypto][Crypto] | Hashing, encoding, encryption, OpenPGP and password tools | [Crypto](docs/Crypto.md) |
| [Developer][Developer] | Structured data, regular expressions, QR codes and conversions | [Developer](docs/Developer.md) |
| [Network][Network] | Subnet planning, lookup and connectivity checks | [Network](docs/Network.md) |
| [Files][Files] | Duplicates, checksums, renaming, images and PDFs | [Files](docs/Files.md) |
| [System][System] | Hardware inventory, process snapshots and live utilisation | [System](docs/System.md) |
| [Custom example][Custom] | Monitor, Crypto and Network together | [Build your own selection](docs/Modules.md) |

### Get started

1. Download a ZIP and [verify its SHA-256 checksum][Sums].
2. Extract the whole folder. Open **Forge.exe** or the named edition executable.
3. Press **Ctrl+K** to find a tool. Monitor has its own Settings menu.

Windows x64 is required. Tested locally on Windows 10 IoT Enterprise LTSC 2021. Windows 11 validation is pending. Packages are unsigned. Keep Windows security protections enabled. See [installation and updates](docs/Installation.md) for portable preferences and the optional per-user PowerShell installer.

## A closer look

| [Hardware monitor](docs/Monitor.md) | [Subnet calculator](docs/Network.md) |
|---|---|
| [![Example CPU history and sensor readings](docs/screenshots/monitor.png)](docs/screenshots/monitor.png) | [![A documentation subnet with network and host bits](docs/screenshots/network.png)](docs/screenshots/network.png) |

[Browse all screenshots](docs/Screenshots.md) · [Change layout and colours](docs/Appearance.md) · [Launch a tool directly](docs/Command-Line.md)

<details>
<summary><strong>Explore all 30 tools</strong></summary>

* **Monitor** — Hardware monitor with graphs, alerts, CSV recording and five display modes.
* **Crypto** — Hash generator, Encoding & decoding, Encryption, OpenPGP, Password tools, Byte utilities, Token & certificate.
* **Developer** — Structured data, Regular expressions, Text workshop, Conversions, Test data, QR codes, Markdown preview, Cron schedules, Colour picker.
* **Network** — Subnet calculator, Network diagnostics, Port reference, MAC manufacturer using a supplied registry.
* **Files** — Folder analysis, File inspector, Split & join, Image tools, PDF pages, Batch renaming.
* **System** — System inventory, Processes & services, Live utilisation.

</details>

## Privacy and security

Forge has no built-in analytics, automatic update checks or uploads. DNS, ping and trace run on request. Opening network paths can also contact other systems. System snapshots run when their tool opens. Settings remember preferences, selected actions, sensor choices and recent tool IDs. CSV recording, file exports, clipboard operations and rename records can expose data. OpenPGP keys stay in the tab until you export them or close it. Back up what you need.

Sensor availability depends on hardware, drivers and permissions. Forge installs no kernel driver. The encrypted file format is documented and has not been independently audited. See [security and reporting](SECURITY.md).

## Build and contribute

Use Windows x64, PowerShell 7 and the .NET 10 SDK.

```powershell
.\build.ps1 -Dev -Edition Full
.\artifacts\Full\bin\Debug\net10.0-windows\Forge.exe
```

[Build and test](docs/Building.md) · [Contributing](CONTRIBUTING.md) · [Architecture](MODULAR_ARCHITECTURE.md) · [Changelog](CHANGELOG.md)

## Licence and acknowledgements

Forge is distributed under the [MIT License](LICENSE). Third-party components retain their own terms. Thanks to the .NET, Bouncy Castle, EFF, PdfPig, ZXing.Net and other contributors listed in [third-party notices](THIRD-PARTY-NOTICES.md).

<sub>To report a security vulnerability privately, email <a href="mailto:admin@mxdzdev.com">admin@mxdzdev.com</a>.</sub>

<!-- release-links -->

[Full]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Full-x64.zip
[Monitor]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Monitor-x64.zip
[Crypto]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Crypto-x64.zip
[Developer]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Developer-x64.zip
[Network]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Network-x64.zip
[Files]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Files-x64.zip
[System]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-System-x64.zip
[Custom]: https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Custom-x64.zip
[Sums]: https://github.com/maxdziubinski/forge/releases/latest/download/SHA256SUMS.txt
[Issues]: https://github.com/maxdziubinski/forge/issues/new/choose
