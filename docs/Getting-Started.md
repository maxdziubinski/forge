# First steps

[Handbook](README.md) · [Installation](Installation.md)

![Forge catalogue showing the six groups of tools](screenshots/home.png)

In Full, press **Ctrl+K**, type part of a tool name and press Enter. The sidebar search also accepts tool keywords. **Favourite** pins the current tool. Recent tools are stored by ID. **Ctrl+B** toggles the sidebar, **Ctrl+Tab** cycles open tools and **Ctrl+W** closes the active tab. Closing a workspace discards its inputs. Preferences offers a startup choice and an additional command shortcut.

## Two quick checks

1. Open **Hash generator**. Leave SHA-256, UTF-8 and lowercase hex selected. Type `abc` without a trailing line break and click **Generate hash**. The result starts with `ba7816bf`. A different result often means the input includes a space or newline.
2. Open **Subnet calculator** in a second tab. Select **Inspect**, enter `192.0.2.42/27` and click **Run**. The network is `192.0.2.32/27`. This calculation is offline.
3. Change tabs to see the original hash. Use **Pop out** for a fresh copy of a tool, or **New window** for its module. Inputs do not follow to the new window.

Most text utilities put options under **Action**. **Open file** reads a small UTF-8 file or supplies its path, depending on the tool. You can also drop a file onto a supported input. **Copy** places the result on the clipboard. **Save as** writes it to disk. Resize multiline output with the bottom-right grip. Double-click it to restore the default size.

System snapshots start automatically. Monitor opens separately and can keep running after the main window closes. See [Monitor](Monitor.md) before trying tray mode.
