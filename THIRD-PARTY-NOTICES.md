# Third-party notices

Forge is distributed under the MIT License. See Forge-LICENSE.txt in the ZIP or LICENSE in the source tree. Each library and asset keeps its original terms. Check the accompanying build-report.json for the components present in this edition. The following inventory covers the suite as a whole. Package versions are pinned in the module lock files.

## Distributed components

| Component | Version | Used by | Licence and acknowledgement |
|---|---|---|---|
| .NET and Windows Desktop runtime packs, win-x64 | See build-report.json | Self-contained applications | Microsoft and contributors, MIT and accompanying third-party terms. Retain the runtime licence and notices supplied in the ZIP. |
| [Bouncy Castle](https://www.nuget.org/packages/BouncyCastle.Cryptography/2.7.0) | 2.7.0 | Crypto | MIT, The Legion of the Bouncy Castle Inc. See BouncyCastle-LICENSE.md. |
| [System.IO.Hashing](https://www.nuget.org/packages/System.IO.Hashing/10.0.0) | 10.0.0 | Crypto | Microsoft, MIT. See Microsoft-MIT.txt and Hashing-notices.txt. |
| [Cronos](https://www.nuget.org/packages/Cronos/0.13.0) | 0.13.0 | Developer | Hangfire OÜ, MIT. See Cronos-LICENSE.txt. |
| [Markdig](https://www.nuget.org/packages/Markdig/1.6.0) | 1.6.0 | Developer | Alexandre Mutel, BSD-2-Clause. Retain Markdig.txt. |
| [ScriptDom](https://www.nuget.org/packages/Microsoft.SqlServer.TransactSql.ScriptDom/180.154.0) | 180.154.0 | Developer | Microsoft.SqlServer.TransactSql.ScriptDom, Microsoft, MIT. See Microsoft-MIT.txt. |
| [YamlDotNet](https://www.nuget.org/packages/YamlDotNet/18.1.1) | 18.1.1 | Developer | Antoine Aubry and contributors, MIT. See YamlDotNet.txt. |
| [ZXing.Net](https://www.nuget.org/packages/ZXing.Net/0.16.11) | 0.16.11 | Developer | Michael Jahn and ZXing contributors, Apache-2.0. |
| [PdfPig](https://www.nuget.org/packages/PdfPig/0.1.16) | 0.1.16 | Files | UglyToad and contributors, Apache-2.0. Includes companion assemblies for fonts, tokens and layout. |

Keep copyright, permission, disclaimer and attribution notices with copies. For Apache components include Apache-2.0.txt, preserve applicable notices and identify changes to upstream files. Forge uses the packaged libraries without source modifications. No additional external application packages appear in the resolved runtime graphs. Framework-dependent builds use the separately installed desktop runtime.

Crypto embeds the [EFF large word list](https://www.eff.org/deeplinks/2016/07/new-wordlists-random-passphrases) from the Electronic Frontier Foundation, unchanged as supplied with the original toolkit. Credit EFF and retain the [CC BY 4.0 licence link](https://creativecommons.org/licenses/by/4.0/) and [source policy](https://www.eff.org/copyright). Identify any future modifications.

## Platform and development

Windows supplies system fonts, Windows Management Instrumentation, graphics and counter APIs and installed drivers. The .NET packs include native runtime and rendering libraries under their accompanying notices. Forge ships no third-party hardware driver. An optional running LibreHardwareMonitor WMI provider is external. No LibreHardwareMonitor binaries are included. The Forge mark follows the polygon design in packaging/Icon.ps1. Gallery images are captures of the application.

The following test dependencies stay outside application ZIPs.

| Scope | Packages | Licence |
|---|---|---|
| Direct | Microsoft.NET.Test.Sdk 17.14.1 | MIT |
| Direct | xunit 2.9.3 and xunit.runner.visualstudio 3.1.5 | Apache-2.0 |
| Transitive | Microsoft.CodeCoverage, Microsoft.TestPlatform.ObjectModel and Microsoft.TestPlatform.TestHost 17.14.1 | MIT |
| Transitive | Newtonsoft.Json 13.0.3 | MIT |
| Transitive | xunit.analyzers 1.18.0, xunit.assert, xunit.core, xunit.extensibility.core and xunit.extensibility.execution 2.9.3 | Apache-2.0 |
| Transitive | xunit.abstractions 2.0.3 | Legacy package references the xUnit project licence. Confirm the historical text before redistributing test binaries. |

Optional interoperability tests invoke a separately installed GnuPG. Neither GnuPG nor its source is bundled. GitHub CLI and the .NET SDK are separate development tools.
