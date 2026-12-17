# Security policy

## Reporting a vulnerability

Email [admin@mxdzdev.com](mailto:admin@mxdzdev.com) to report a vulnerability privately. Keep security details out of public issues, discussions and pull requests.

Provide the version, edition, Windows build, affected feature, likely impact and a minimal reproduction using disposable data. Never send passwords, access tokens, real keys, decrypted documents or complete logs. Please allow time for assessment before public disclosure. No response deadline or independent certification is promised.

The maintainer should acknowledge reports privately, check affected versions with disposable inputs, agree on a disclosure window and publish remediation guidance with the fix. Reporters can request attribution or anonymity. Keep technical details private until a coordinated release. Remove machine names, usernames, paths and hardware identifiers from attachments.

## Local data

* Forge makes no built-in analytics, telemetry, automatic update or key-server requests. DNS and ICMP diagnostics send requests to resolvers, destinations or intervening hosts. Windows may contact remote file shares, cloud folders, clipboard services or drivers independently.
* Preferences normally live under `%LOCALAPPDATA%\Forge`. Portable mode uses `Settings` next to the executable. Files can contain five recent tool IDs, favourites, initial tools, layout, selected operations, theme names, display identifiers, sensor choices and labels. Settings updates can leave a previous `.bak` copy. Clearing recent tools updates the active file. Close all instances before managing backups.
* Tabs hold content in process memory until closed. Forge has no workspace-content restoration, application crash uploader or automatic document backups. Opening a System snapshot reads local data immediately. Most environment values are masked, but names, hardware, installed applications and network details can be identifying. CSV recording persists when enabled. Review logs, clipboard contents, exports and rename records before sharing.
* File dialogs request exclusion from Recent Items. Copy actions request exclusion from Windows clipboard history and cloud sync. Other software may retain contents. There is no timed clipboard erasure. Keep sensitive work off shared or synchronised storage.

## Operating safely

* Obtain releases from the named repository. Check the ZIP against its SHA-256 entry. A hash cannot protect against a compromised publishing account. Binaries are unsigned.
* Forge runs as the current user. Keep Windows security protections enabled. Network diagnostics, network file paths, clipboard synchronisation and optional external sensor providers have separate trust boundaries.
* Tool inputs are excluded from preferences and recent activity. Windows, managed memory, crash dumps, clipboard tools and temporary files can retain sensitive material. CSV logs and rename records may disclose hardware or filenames.
* Prefer SHA-256 or stronger modern digests for integrity. MD5 and SHA-1 remain for compatibility. Check OpenPGP fingerprints independently. Decoding a JWT does not verify it. The encrypted file format has no independent security audit.
* Treat themes, structured data, media, archives and key imports as untrusted. Keep backups before changing files. Release packages contain no drivers. See [third-party notices](THIRD-PARTY-NOTICES.md).
