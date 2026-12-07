# AutoRefreshHDR Starts ConfigEditor in the System Tray

## Summary

After loading its configuration and confirming that at least one global feature is enabled, AutoRefreshHDR checks whether ConfigEditor is running. If not, it starts the ConfigEditor executable from the same installation directory with the `--tray` argument.

## Behavior

- AutoRefreshHDR does not start ConfigEditor when its settings disable all monitored features and it exits immediately.
- If ConfigEditor is already running, AutoRefreshHDR leaves its current window and tray state unchanged.
- ConfigEditor launched with `--tray` creates its notification area icon and initializes normally while keeping the editor window hidden.
- The tray menu's `Open ConfigEditor` command shows the editor. Starting ConfigEditor without the argument continues to open the window.
- If `ConfigEditor.exe` is not present beside AutoRefreshHDR, the core continues without starting it.

## Related files

- [`src/AutoRefreshHDR/Program.cs`](../../src/AutoRefreshHDR/Program.cs)
- [`src/ConfigEditor/Program.cs`](../../src/ConfigEditor/Program.cs)
- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`src/ConfigEditor/ConfigEditorTrayContext.cs`](../../src/ConfigEditor/ConfigEditorTrayContext.cs)
- [`README.md`](../../README.md)
