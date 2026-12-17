# Forge Monitor

[Handbook](README.md) · [Switches](Command-Line.md)

Choose **Hardware monitor** in Full or run Forge Monitor.exe. A dashboard opens by default. This is a read-only monitor. Forge does not install a kernel driver or change clocks, fans or voltages.

![Dashboard with example CPU and memory readings and recent CPU history](screenshots/monitor.png)

## Find a useful reading

1. Select **CPU utilisation** in the sensor table. The chart shows recent samples. The table shows the current value, minimum, average and maximum. Allow a few polling intervals for the graph to fill.
2. Select **RAM used** to view memory consumption. Fixed capacities such as RAM total do not need a time-series graph.
3. Open **Settings**. Select CPU utilisation, RAM used and RAM available. Change their order with Move up and Move down. Choose a label or colour if needed. Save, then open **Compact**. Expect the same readings in the chosen order. Clear the selection to restore defaults.

![Compact display with selected counters](screenshots/compact.png)

## Choose a display

| Mode | Use it for | Controls |
|---|---|---|
| Dashboard | Chart and sensor table | Select a row. Set graph colour, line width, grid, fill and history. |
| Compact | Small resizable panel | Change font size, precision, units and text-only mode. Right-click for controls in text-only mode. |
| Widget | Floating desk display | Set columns, border, opacity, transparency and always-on-top. Ctrl+Alt+F10 restores mouse input after widget click-through. |
| Overlay | Click-through readings over other windows | Select a display, corner, horizontal and vertical inset, width, scale and opacity. Toggle Overlay again or use the tray menu to hide it. |
| Tray | No dashboard on screen | Choose tooltip readings. Use the notification-area menu to restore a window or exit. |

For games try a borderless window. The overlay is an ordinary topmost Windows window. Exclusive fullscreen, secure desktops and some other topmost surfaces can hide it. It does not inject code into a game. High contrast forces full opacity. The overlay shares Compact's sensors. Adjust placement with it visible to preview changes. **Cancel** or closing preferences restores the previous presentation. **Save** keeps changes. Recording and alert settings should be confirmed before relying on them.

## Sampling, recording and alerts

Default sampling is 1,000 ms. Choose 500–60,000 ms and 1–60 minutes of bounded history. Shorter intervals increase overhead. Startup chooses Monitor's display on its next launch. The optional script installer separately controls sign-in startup.

Enable **Record CSV** and set an interval in seconds. After saving, look under `MonitorLogs` in the active settings folder. CSV rows contain UTC time, sensor name, value and unit. Files rotate daily or around 8 MiB. Rotation does not limit total storage. Disable recording and manage old files yourself. Review hardware details before sharing.

Set a temperature threshold in °C even when display units are Fahrenheit, or set a utilisation percentage. Zero disables that threshold. Hysteresis requires the reading to drop below the threshold by the configured margin before another crossing. Cooldown limits repeated notifications. Notifications depend on Windows settings.

## Missing sensors

Windows counters and graphics drivers determine available readings. The busiest GPU engine is not an average of all engines. Relative power is displayed as a percentage. CPU temperature, motherboard readings and some GPU data may be absent. If you already use a trusted LibreHardwareMonitor installation, you can opt into reading its running local WMI provider. Forge does not start or install it. A separate provider may have its own driver and elevation requirements. Forge requests no elevation and installs no services. Leave the option off if the provider is unavailable or untrusted. Unsupported providers and denied queries can leave gaps. Avoid changing security protections to obtain extra readings.

Dashboard, overlay and tray share one sampling session. Close the tray session before switching between portable and standard settings. The dashboard screenshot uses a privacy-filtered subset of measured counters.
