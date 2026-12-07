# ConfigEditor System Tray Menu

## Summary

ConfigEditor now hosts the AutoRefreshHDR notification area icon using the existing application icon. The editor remains available in the background when its window is closed, allowing users to reopen it or control the main application from the tray.

## Behavior

- The tray menu provides `Open ConfigEditor`, `Restart AutoRefreshHDR`, and `Exit AutoRefreshHDR`.
- Double-clicking the tray icon opens or restores the editor.
- Closing the editor window hides it while keeping the tray icon active.
- Restart and exit signal the matching AutoRefreshHDR process to restore its display settings and exit cleanly. The process is force-stopped only if it does not respond within ten seconds.
- Process controls match the executable path in ConfigEditor's installation directory so a separate installation is not stopped accidentally.
- Exit closes the editor and removes the tray icon after stopping AutoRefreshHDR.

## Related files

- [`src/ConfigEditor/ConfigEditorTrayContext.cs`](../../src/ConfigEditor/ConfigEditorTrayContext.cs)
- [`src/ConfigEditor/Services/ConfigService.cs`](../../src/ConfigEditor/Services/ConfigService.cs)
- [`src/ConfigEditor/Program.cs`](../../src/ConfigEditor/Program.cs)
- [`assets/AutoRefreshHDR.ico`](../../assets/AutoRefreshHDR.ico)
