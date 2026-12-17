# Adding a Forge tool

## Within a module

1. Choose a stable lower-case hyphenated ID. Add a record to that module's tools.json with Id, Name, Icon, Description and Keywords. The host derives the module from the embedded catalogue. Each registration must have a working view.
2. Add the behaviour to the module and unit-test it independently. Put new dependencies in the owning project. Inspect licence texts, lock versions and update package checks for all other profiles.
3. Route the new ID through the module's IModule.Create factory. Use Workbench for a bounded command and text output. Its delegate receives the operation, a snapshot of the input, a cancellation token and progress sink. For richer interactions use a native view. Implement IWork.CancelIfBusy for long-running work. Dispose data sources and subscriptions when no longer needed.
4. Follow [THEMING.md](THEMING.md). Use semantic resources, explicit accessible labels and consistent focus behaviour. Avoid interactive web renderers and remote font, image or document loads.
5. Save only harmless options, such as an action name. Do not persist input, file names, key material, tokens or results. Treat files, clipboard contents and structured documents as untrusted. Bound inputs and output expansion. Do not echo sensitive values in error messages.
6. Preserve originals, preview and confirm destructive changes, stage output, use create-new semantics where possible, and clean up only files owned by the operation. Test cancellation and error paths on synthetic data.
7. Test the new tool by ID in both its standalone and full packages. Extend the architecture, package and visual checks. The command palette, home groups, CLI lookup and build report consume the same catalogue.

## Output and snapshots

Workbench automatically adds a resize grip. In a custom WPF view, create a multiline box with `Ui.Text("Output", height: 180, output: true)` and add `Ui.ResizableOutput(box)` to the layout. Keep the box reference for copy and save actions. Use a scrolling page so tall outputs stay accessible.

Use `snapshot: true` only for local, read-only Workbench commands that need no input. The delegate runs once when a new view loads, on action selection and on Run. Switching back to a cached tab keeps the result. Network requests and actions that modify data must remain explicitly user initiated.

## New module

Create a net10.0-windows project named Forge.<Module> with one public IModule implementation and a tools.json file. Depend on UI and any genuinely necessary shared abstraction. Update the build map and profile validation, solution, graph allowlist, package tests, licence inventory, CLI documentation and installer list. For a different event loop, add an explicit host entry like Monitor and test that the WPF shell stays unloaded. Do not scan directories for executable plugins.

## Review gates

A complete addition has tests for bad input, resource limits, Unicode where relevant, cancellation and a representative success case. Exercise a clean standalone publish and the full catalogue. Check that removing the module does not leave exclusive assemblies in another edition, and that shared settings remain readable. Use the same implementation in every edition.
