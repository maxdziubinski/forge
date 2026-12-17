# Appearance in Forge

## Choose a look

Open **Appearance** on the toolbar, **Preferences → Appearance**, or **View → Appearance** in menu layouts. In Monitor, use **Appearance** on the dashboard, **Style** in compact mode or the right-click menu. Ctrl+P also opens it from a Monitor window. The built-in styles, colours and controls come from the shared Appearance project. Standalone Monitor contains no WPF shell.

![Appearance settings](docs/screenshots/appearance.png)

1. Pick **Global** or the active module's **Override** in the first dropdown. The suite home edits the global theme. To edit an override, first open that module. For Monitor, open its own window.
2. Choose a thumbnail or the style dropdown. This loads all recommended settings for the style. Next choose a scheme independently. For example, choose Classic followed by Dark, or Modern followed by OledBlack. System follows the Windows app colour preference.
3. The sample and the open window update as you edit. The preview graph and button are design illustrations. Open tool input is retained. **Apply** writes the library. **Cancel** restores the theme used when you opened the editor. Use global removes the current override when applied.
4. To keep a variation, type a unique name under the selectors and choose **Save copy**. Select it from the last dropdown, change its name and use **Rename**. Apply commits the library changes. Export writes a separate file immediately. Import loads a candidate for preview.
5. **Reset property** restores the highlighted property to its style default. **Reset style** restores the whole style, including the recommended scheme. **Factory defaults** clears custom themes and overrides after confirmation and Apply. These commands do not change monitoring or tool settings.

If a layout becomes hard to use, exit the app, including any Monitor tray session, then run `Forge.exe --reset-theme`. Add `--portable` for portable settings. A standalone executable accepts the same switch. This moves the entire local appearance library to a uniquely named backup before starting with defaults.

## Comparisons

See the [gallery](docs/Screenshots.md) for the same digest rendered in Modern, Classic, Retro and Technical, and the [appearance guide](docs/Appearance.md) for all six styles.

## Advanced settings

| Group | Editable values |
| --- | --- |
| Colours | Six hexadecimal RGB digits without a leading hash. Canvas, Sidebar, Input, Surface, Text, Muted, Accent, Border, Primary, Selected, Graph and Warning |
| Text | Installed Typeface and Monospace families, font size 11–22 |
| Layout | Scale 80–150%, Normal, Compact or Spacious density, spacing 0–16, padding 2–14, corner radius 0–18, border width 0–3, sidebar width 185–360, icon size 12–25 |
| Navigation | Automatic, Sidebar, Menu or Hidden. Ctrl+B toggles the sidebar and Ctrl+K opens commands |
| Icons | Automatic, Outline, Pixel or Text. Pixel uses aliased, heavier original paths |
| Window | Native or branded WPF caption, opacity 75–100%, shadow 0–50%, entry transition 0–250 ms |

Windows high contrast overrides palette colours, and supported controls use visible keyboard focus. The palette checks the main foreground/background pairs and corrects poor contrast. An inaccessible imported colour can therefore render differently from its raw value. Some Windows-owned surfaces, including file dialogues, notification balloons and native window frames, use the operating system's styling. The Forms renderer maps the shared colour, type, menu, density and opacity settings to native controls. WPF-specific radii, shadow, title and transition settings cannot all be expressed on those controls. The styles do not emulate an entire historical OS. Not every DPI, contrast and font combination has been tested.

## Monitor-specific display settings

Open **Settings** on the Monitor window. Check sensors, select a row and move it up or down. Labels and valid six-digit colours preview as you edit them. **Reset label and colour** restores the selected sensor's defaults. Clearing the sensor list restores defaults. Selection and order govern compact mode, overlay, widget and tray. The dashboard contains all available readings. Selecting a changing reading shows its graph. Fixed drive, RAM and dedicated GPU memory capacities display their current size and skip graphing, history and statistics.

Open displays preview visual edits as readings arrive. **Save** commits the settings. **Cancel**, Escape or closing the dialogue restores the saved view. Sampling, recording, alert notifications, startup and click-through changes wait for Save. Previewing a shorter graph window preserves the stored history until Save.

* History spans 1–60 minutes. Adjust sample interval, temperature unit, precision, graph colour, width, background, fill and grid. Temperature alerts are configured in °C even with Fahrenheit display.
* Click or hold the up/down arrows beside numbers, or type a value directly. The sampling interval steps by 100 ms. Other numbers step by one. Click a category to collapse it, use the **…** button beside a colour to pick it, and click **Save** to apply your changes. **Cancel** discards edits.
* Widget columns provide horizontal and vertical arrangements. Use **Text only** for reduced chrome. Right-click to restore settings. Widget opacity is independently limited to 25–100%. Borderless, topmost and colour-key transparency depend on Windows composition.
* Widget click-through registers **Ctrl+Alt+F10** first. If registration fails, click-through remains off. It is deliberately not persisted. Press the shortcut to regain pointer access, or exit Monitor and relaunch.
* Compact and widget modes have no chart repaint loop. Rendering runs on sample updates and ordinary Windows paint events. The editor, font enumeration and preview thumbnails are created on demand.

### Desktop and game overlay

Use **Overlay** on either toolbar, **View → Overlay**, the right-click menu or the tray menu. The check mark indicates an active overlay. Use the same command to turn it off. To launch directly, run `Forge.exe --monitor --overlay` or `"Forge Monitor.exe" --overlay`. To use the overlay as the default standalone view, set **Appearance → Startup** in Monitor preferences to **Overlay**.

[Monitor settings and display modes](docs/Monitor.md)

* Choose **Primary** or a Windows display name in the **Overlay** group. A disconnected display falls back to the primary screen. Set the corner and the horizontal and vertical insets in pixels from its edges. Positions are constrained to the display.
* **Width** sets the base column width. **Size** scales the whole overlay from 60 to 200%, in addition to display scaling. Height follows the selected sensor count. Long lists wrap into columns. If space runs out, reduce size or select fewer sensors.
* **Opacity** ranges from 20 to 100%. Windows high contrast uses 100%. Adjust any overlay setting to see the change immediately. If the overlay was off, a temporary preview appears until the dialogue closes. Overlay and Compact share units, number precision, labels, colours, warning thresholds and sensor order.
* This overlay is always click-through. Use **Hide overlay** in the Monitor tray menu even if all other windows have closed. Hiding the last view ends monitoring unless tray mode was requested.
* Forge uses a [layered Windows window](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features) and does not change or hook games. Desktop, windowed and borderless modes allow Windows to compose the overlay. [Exclusive fullscreen](https://devblogs.microsoft.com/directx/demystifying-full-screen-optimizations/) can prevent it from appearing.

## JSON interchange v1

```json
{
  "Version": 1,
  "Theme": {
    "Style": "Classic",
    "Scheme": "Dark",
    "Typeface": "Segoe UI",
    "Monospace": "Consolas",
    "FontSize": 13,
    "Navigation": "Menu",
    "CornerRadius": 0,
    "Density": "Compact",
    "Padding": 5,
    "Accent": "96C9FF",
    "Graph": "7BDBC1",
    "AnimationMs": 0,
    "ShadowPercent": 0
  }
}
```

Import and export cover a single theme, without paths, module assignments or saved tool data. Export produces the full set of values. Missing fields take the Theme class defaults, so use an export as the starting point for hand editing. Imports are limited to 16 KiB with maximum JSON depth five. Unknown members, duplicate properties, integer enums, malformed colours, unsupported versions and out-of-range dimensions are rejected. Font names allow only simple family-name characters. No XAML loading, script evaluation, external resources or arbitrary type deserialisation is supported. A corrupt settings file falls back to defaults and is retained for recovery.

## Extending the renderers

* Add a typed setting to src/Appearance/Theme.cs. Update its range validator, recommended presets, editor metadata, export example and tests. Preserve old version semantics or write an explicit migration.
* Resolve colour values through Palette. Canvas is the workspace, Sidebar is secondary chrome, Surface is raised content, Input is the editor, Primary is the action fill, Text and Muted are foregrounds. Accent, Hover, Selected, Disabled, Border, Output, Warning, Error and Graph describe states and outcomes.
* WPF uses src/UI/Theme.xaml and Skin.Apply. Use DynamicResource for measurements and Ui.Brush for bound shared brushes. Keep form input in the view and logic outside the theme switch. The shell reuses commands across menu and sidebar. Avoid replacing tool trees on palette changes.
* Monitor uses src/Monitor/Design.cs and Display.cs. Dispose replaced GDI resources. Work from Sample and History only. Never query a sensor in Paint. Keep chart logic off compact and tray paths.
* Global and per-module assignments live in appearance.json under the active settings root. An override follows the active module inside the WPF window. A separate process reads settings at startup. Reopen already running independent processes after changes made elsewhere.
* Run the visual project and compare all captures. It verifies the digest and source survive switching, checks preview cancellation, and opens and closes the catalogue views. Also test keyboard navigation, contrasting schemes, Windows high contrast and display scaling on target hardware.
