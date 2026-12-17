# Forge System

[Handbook](README.md) · [Monitor](Monitor.md)

Open **System inventory**, **Processes & services** or **Live utilisation** with Ctrl+K. These views are read-only. They cannot stop processes, edit services or modify startup commands.

## System inventory

Choose Windows & uptime for the operating system, architecture and elapsed time since startup. Choose Processors, Graphics, Memory, Board & BIOS, Storage, Storage health or Battery for the relevant device information. For example, Memory can show a row for each reported memory device with its capacity and configured speed. Battery data may be absent on a desktop. Storage health uses Windows provider data and cannot predict drive failure.

![Example Windows inventory with synthetic uptime](screenshots/system.png)

## Processes & services

Choose Processes for a frozen list of names, process IDs and working sets in MiB. Start a harmless application, then click **Run** and look for its entry. The previous snapshot remains unchanged until you refresh. Services shows service state and startup mode. Startup commands lists names and locations, Installed software reads uninstall records and Environment masks most values except selected Windows defaults. Software installed through other mechanisms can be missing.

Both snapshot tools run when opened and when Action changes. Switching tabs preserves the last result. Click Run for a new timestamp. A blank or incomplete result can mean an unavailable WMI provider or insufficient access. Process names, paths, environment variable names and hardware details can still be sensitive. Inspect output before copying or saving.

## Live utilisation

Open this view and wait for the first update. Expect CPU utilisation, memory readings and any available GPU counters. Values change approximately once a second while loaded. Use Monitor when you need history, logging, alerts or a separate display.
