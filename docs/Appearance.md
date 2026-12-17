# Appearance

[Handbook](README.md) · [Compare screenshots](Screenshots.md)

Open **Appearance** in the suite or Monitor dashboard. Compact calls it **Style**. Classic layouts also expose commands through menus.

1. Choose Global, or a module such as Monitor. Select **Classic** and then **Dark**. Inspect the menus, density and sample controls. Try **Modern** with the same palette to compare layouts.
2. Under advanced settings change the typeface, monospace font, size, scale, density, spacing, borders, navigation, icon treatment or colour fields. Use installed fonts and six-digit colour values. Blank colour overrides inherit the palette. Some controls are native and follow Windows.
3. **Apply** keeps the preview. **Cancel** rolls back the preview. **Use global** removes a module override. Reset an individual property, a style or the entire library with the corresponding reset option. Export important presets before restoring defaults.

![Appearance editor with style previews and advanced settings](screenshots/appearance.png)

Styles are Modern, Fluent, Classic, Retro, Technical and Minimal. Schemes include System, Light, Dark, OLED black, Midnight blue, Nord, Dracula, Gruvbox, Solarised light and dark, Windows grey, High contrast and Custom. Windows high contrast takes priority. Some effects depend on the control and display mode. Another running process may need to reopen before it sees saved changes.

Name a theme and use **Save copy** to preserve a preset before changing it. Rename a custom copy, or export and import versioned JSON. The importer validates data and rejects unsupported versions. Avoid editing colours so that selected text blends into the background. If the interface becomes unreadable, exit other sessions and run `.\Forge.exe --reset-theme`, adding `--portable` where appropriate.
