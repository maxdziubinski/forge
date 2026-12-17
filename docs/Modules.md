# Choosing an edition

[Handbook](README.md) · [Installation](Installation.md)

Each ZIP is independently runnable. Full contains the same implementations as the standalone editions. A standalone physically omits other module assemblies. A missing tool requires another edition or a new build.

| Package | Monitor | Crypto | Developer | Network | Files | System |
|---|:---:|:---:|:---:|:---:|:---:|:---:|
| Full | ✓ | ✓ | ✓ | ✓ | ✓ | ✓ |
| Monitor | ✓ | | | | | |
| Crypto | | ✓ | | | | |
| Developer | | | ✓ | | | |
| Network | | | | ✓ | | |
| Files | | | | | ✓ | |
| System | | | | | | ✓ |
| Custom example | ✓ | ✓ | | ✓ | | |

**Just monitoring** — extract Monitor and run `& '.\Forge Monitor.exe' --compact`. Its Windows Forms display runs independently of the suite shell.

**Just cryptography** — open Forge Crypto.exe. To go straight to a workspace use `& '.\Forge Crypto.exe' --tool pgp`.

**Mixed use** — Full can launch any included module separately. The Custom ZIP is a fixed example. To choose a different combination, build it from source with `.\build.ps1 -Edition Custom -Modules Files,Developer`. The script installer can also build this selection. Changing which tools are visible in the UI never changes the installed binaries.

By default editions share the same local preferences directory. Shared appearance and navigation preferences coexist with per-module overrides, tool action choices and window layouts. Portable folders can keep independent settings. When multiple windows use Monitor they share its first running session and settings location. Exit the tray session before changing locations.
