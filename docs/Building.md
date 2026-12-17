# Building Forge

[Handbook](README.md) · [Full command reference](../BUILDING.md) · [Release process](../RELEASE.md)

Use Windows x64, PowerShell 7.2 or later and a fully patched .NET 10 SDK with desktop targeting support. Work in the repository root. The first restore uses NuGet. The optional `-Offline` flag is for an already populated package cache. It disables advisory retrieval for that invocation.

```powershell
.\build.ps1 -Dev -Edition Full
.\artifacts\Full\bin\Debug\net10.0-windows\Forge.exe
.\build.ps1 -Dev -Edition Monitor
.\build.ps1 -Edition Custom -Modules Crypto,Developer
```

Development builds incrementally compile one edition. An ordinary publication creates a self-contained release under `dist\Release\win-x64`. Use `-FrameworkDependent` on machines with the .NET 10 Desktop Runtime installed. Do not distribute a development bin directory.

```powershell
. .\packaging\Environment.ps1
dotnet restore Forge.slnx --locked-mode
dotnet test Forge.slnx -c Release --no-restore
.\clean.ps1 -DryRun
```

Unit tests use synthetic sensor and environment inputs by default. The optional `FORGE_TEST_LIVE_INVENTORY=1` setting enables local hardware and system integration checks. Visual and packaged Monitor tests can display live system data and create captures. Use an isolated Windows environment for those tests. Close running copies before rebuilding. Review locked dependency changes, licences, test coverage and module boundaries together. The release script uses stable external filenames. The optional installer uses the internal build folder.
