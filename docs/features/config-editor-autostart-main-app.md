# ConfigEditor Auto-Start of AutoRefreshHDR

## Summary

When `ConfigEditor` starts, it checks whether any `AutoRefreshHDR` process is currently running in Windows. If none is running and `AutoRefreshHDR.exe` exists in the application directory, `ConfigEditor` automatically launches it.

## Behavior

- During `ConfigEditorForm` initialization, `Load` creates/loads the default `appsettings.json` first, and `Shown` invokes `ConfigService.EnsureMainAppRunning` before starting the background update check.
- Process detection checks `Process.GetProcessesByName("AutoRefreshHDR")` across Windows to avoid starting duplicate instances even if `AutoRefreshHDR.exe` is already running from another location.
- If `AutoRefreshHDR.exe` does not exist in the `ConfigEditor` directory (for example, when running `ConfigEditor` standalone in a local debug build), startup proceeds silently without an error.
- If `AutoRefreshHDR.exe` exists and fails to launch, `ConfigEditorForm` shows a warning dialog without blocking use of the editor.
- The updater passes `--skip-main-app-autostart` when the core was stopped before updating, so reopening ConfigEditor preserves that state.
- In `AutoRefreshHDR.Updater`, when restarting both applications after an update, `AutoRefreshHDR.exe` is started before `ConfigEditor.exe` so `ConfigEditor` sees the running process and does not spawn a second instance.

## Related files

- [`src/ConfigEditor/Services/ConfigService.cs`](../../src/ConfigEditor/Services/ConfigService.cs)
- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`src/Updater/UpdateForm.cs`](../../src/Updater/UpdateForm.cs)
- [`tests/AutoRefreshHDR.ConfigEditor.Tests/ConfigServiceTests.cs`](../../tests/AutoRefreshHDR.ConfigEditor.Tests/ConfigServiceTests.cs)
