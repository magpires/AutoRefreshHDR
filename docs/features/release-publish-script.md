# Release Publishing Script

## Summary

The PowerShell release script publishes the application bundle to `releases/x.y.z` and creates the ZIP asset expected by the GitHub update checker.

## Behavior

- Publishes `AutoRefreshHDR`, `ConfigEditor`, and `AutoRefreshHDR.Updater` for `win-x64` as framework-dependent single-file applications with ReadyToRun.
- Passes the selected release version to all three projects so the ConfigEditor assembly version matches the GitHub release tag used by update checks.
- Projects use `0.0.0` as a neutral local-build version. The selected version is supplied only by the release script through `-p:Version`, avoiding per-project version edits.
- Keeps all published files under the versioned directory and creates `releases/AutoRefreshHDR-vx.y.z.zip` containing that versioned root folder.
- The ZIP is ready to attach to the matching GitHub Release. The script does not create or upload GitHub Releases.
- `appsettings.json`, restart scripts, and `Utils/hdr_switch_tray.exe` remain part of the full package.

## Related files

- [`scripts/publish-release.ps1`](../../scripts/publish-release.ps1)
- [`scripts/publish-release.bat`](../../scripts/publish-release.bat)
- [`src/Updater/AutoRefreshHDR.Updater.csproj`](../../src/Updater/AutoRefreshHDR.Updater.csproj)
