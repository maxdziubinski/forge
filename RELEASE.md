# Releasing Forge

These commands run from the checkout root in PowerShell 7.2+ on Windows x64 with the .NET 10 SDK. Preparation, checks and preview run locally. An ordinary restore can contact NuGet for dependencies and advisory data. No release step publishes a production release.

## 1. Review the source

1. Review changes, licences and provenance. Confirm rights to the toolkit and assets. Include the [MIT License](LICENSE) and keep THIRD-PARTY-NOTICES.md and upstream licence files intact.
2. Check the destination in packaging/repository.json. Run `.\packaging\Set-Repository.ps1 -Repository 'maxdziubinski/forge'` to regenerate the README links locally. Verify the download addresses below once GitHub has a latest release.
3. Update Directory.Build.props, packaging/app.manifest, CHANGELOG.md and `docs/releases/vX.Y.Z.md` together. Refresh tool documentation, dependency inventory and screenshots. Review packaging/public-files.txt explicitly for new or removed files. No release should contain secrets, real settings, clipboard dumps, keys or host-specific paths.
4. Run a connected locked restore and review all advisories, including the security status of the SDK and self-contained runtime. Report unresolved concerns privately. Do not treat an offline restore as a vulnerability check.

```powershell
. .\packaging\Environment.ps1
dotnet restore Forge.slnx --locked-mode -p:NuGetAuditMode=all
dotnet test Forge.slnx -c Release --no-restore
.\packaging\CheckDocs.ps1
```

## 2. Prepare and verify packages

Close running copies, including the tray session, first. Use a clean checkout and an interactive Windows desktop.

```powershell
.\release.ps1 -Prepare
.\release.ps1 -Verify
.\tests\Install.ps1
.\tests\MonitorPackaged.ps1
```

Use `-KeepBuildFiles` with Prepare to keep intermediate host binaries for investigation or when another process locks them. Prepare does a clean publish per edition, checks the payload and ZIPs and writes stable copies in `dist/public`. It prepares `dist/release-notes.md` for GitHub. The manifest lists version, tag, architecture, file sizes, SHA-256 and modules. SHA256SUMS.txt covers all eight ZIPs and the manifest. The list cannot hash itself. Keep the internal `dist/Release/win-x64` outputs until verification is complete.

For local checks of a subset use `.\release.ps1 -Prepare -Editions Full,Monitor` then Verify. The Custom example always uses Crypto, Monitor and Network. Work in a fresh build folder for subsets. Only files listed by the current manifest and its checksum list belong to that set. Never upload the directory by wildcard. Rebuild the complete set for a release. If a previous candidate is present, retain its manifest alongside its ZIPs for overwrite checks. Move changed or unrecognised contents aside first.

Verify checks manifests and hashes, runs locked restore, automated tests, documentation checks and extracted application startup. `-NoDesktop` skips interactive launches for CI. `-Offline` on either local command uses the package cache without checking advisories. The GitHub Actions workflow builds and tests only. It neither uploads assets nor publishes a release.

Before public distribution, test the downloaded ZIPs as a standard user on fresh Windows 10 IoT Enterprise LTSC and Windows 11 x64 environments. Test offline startup without a preinstalled runtime, bad input, a missing module DLL in a disposable copy, upgrade, multiple DPI settings, themes, tray exit and hardware providers where available. Record the actual environments. Verify signatures separately if code signing is added. If signing is introduced, sign the published program files before creating the build report and ZIPs. Verify Authenticode and timestamp status independently, then regenerate the archive hashes. Never commit a signing key or use a self-signed test certificate as publisher evidence.

## 3. Screenshots and preview

```powershell
dotnet run --project tests/Visual -c Release -- --gallery
.\tests\Packaged.ps1 -Editions Monitor -CaptureCompact
.\packaging\PublicSource.ps1
.\packaging\Preview.ps1
```

The first command runs the production suite and Monitor views with temporary settings and sample files. It renders WPF content and captures Windows Forms with live local readings. The second captures standalone Compact. These commands write to the ignored `artifacts/gallery` directory. Review each image for private details before copying it into docs/screenshots. Use synthetic provider fixtures to avoid revealing processor, uptime or inventory information. Keep screenshot captions accurate. The installer is a script with no graphical wizard.

PublicSource copies only the reviewed list and LICENSE into `public/Forge`. It refuses existing directories. Use a fresh `-Name` for a later export and give the same name to Preview. Preview uses local Markdig rendering with GitHub-like styling. Review links, images and the actual GitHub rendering before publishing.

## 4. Separate approval and upload

Stop until the owner approves the actual source, licence, repository, version, contents and distribution. Use only the reviewed export for a new repository. Inspect staged paths before committing. Use an approved Git identity. The destination is public. Confirm the private reporting address in SECURITY.md works and verify branch and workflow permissions. Push reviewed source and the matching tag only after separate authorisation. Verify the remote tag points at the reviewed commit.

Only when explicitly authorised to upload, with GitHub CLI authenticated to the intended account, run the following in the verified checkout with its matching build outputs.

```powershell
.\release.ps1 -CreateDraft -ConfirmUpload
```

This is the only network publication command in the release script. It requires the configured repository, confirmed licence file, complete set, matching checksums, prepared links and an existing remote tag. It uses [GitHub CLI draft creation](https://cli.github.com/manual/gh_release_create) and uploads the assets. A draft still sends data to GitHub. Do not run it for local preparation. Review every draft field and asset. Visibility changes and publishing the draft require separate manual approval.

Make the approved public version the latest regular release to activate [GitHub latest download links](https://docs.github.com/en/repositories/releasing-projects-on-github/linking-to-releases). Use `https://github.com/maxdziubinski/forge/releases/latest/download/Forge-Full-x64.zip` and the equivalent stable filenames on the website. Check each link, compare downloaded hashes, and only then update portfolio links. Keep the tag tied to its original asset set. Use a new version for fixes.
