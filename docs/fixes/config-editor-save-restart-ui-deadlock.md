# ConfigEditor Save and Restart UI Deadlock

## Summary

Changed the `Save & Restart` click handler to await the AutoRefreshHDR restart asynchronously instead of synchronously blocking the Windows Forms UI thread.

## Behavior

- The ConfigEditor remains responsive while AutoRefreshHDR receives its graceful shutdown signal and exits.
- The save button is disabled while the restart is in progress to prevent overlapping restart requests, then re-enabled when the operation completes or fails.
- Removed the synchronous wrapper that blocked on `RestartMainAppAsync`.

## Related files

- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`src/ConfigEditor/Services/ConfigService.cs`](../../src/ConfigEditor/Services/ConfigService.cs)
