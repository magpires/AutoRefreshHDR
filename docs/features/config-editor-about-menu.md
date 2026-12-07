# ConfigEditor About Menu

## Summary

The ConfigEditor has a native top menu with `Help > About...`. The About dialog identifies AutoRefreshHDR, shows the installed version and developer, and offers a manual update check.

## Behavior

- The About dialog displays the `AutoRefreshHDR` application icon beside the application title, assembly version, and developer `magpires`.
- `Check for updates` runs the same release check used at startup.
- The dialog reports when the installed version is current and surfaces errors from a manual check.

## Related files

- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`docs/features/automatic-updates.md`](automatic-updates.md)
