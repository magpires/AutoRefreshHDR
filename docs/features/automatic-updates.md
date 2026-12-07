# Automatic Updates

## Summary

The ConfigEditor checks the public GitHub Releases API for the latest stable AutoRefreshHDR release when its main window opens. The check runs asynchronously and does not prevent normal use when GitHub is unavailable. Users can also start a check from `Help > About...`.

## Update flow

- The release tag is compared with the installed assembly version. Only a newer stable release offers an update.
- The available-release dialog offers `Update now` and `Remind me later`. Choosing later dismisses the prompt; the next ConfigEditor launch checks again.
- The matching `AutoRefreshHDR-vx.y.z.zip` asset is downloaded to a unique temporary staging directory. The ConfigEditor reports download progress, verifies the SHA-256 digest returned by GitHub, safely extracts the archive, and confirms that the ConfigEditor, main app, and updater executables are present.
- The archive may contain one version-named root folder, as the existing release ZIP does. The updater applies its contents to the current application directory while preserving the user's root `appsettings.json`.
- The updater runs from the temporary extracted package, so it can replace the installed ConfigEditor and updater executables. It makes backups before replacing files and rolls back changed files if application fails.
- If the target directory is not writable, the updater requests UAC elevation. If that request is canceled, it leaves the installation unchanged.
- Before copying files, the updater signals a running AutoRefreshHDR process to restore its active display settings and exit; it force-stops it only if it does not exit within ten seconds. The auxiliary HDR tray process is also stopped before its executable is replaced.
- On success, the updater reopens the ConfigEditor and starts AutoRefreshHDR only if it was running before the update. When it was stopped, the reopened editor receives `--skip-main-app-autostart` so its normal startup behavior does not change that state.
- When restoring both applications, the updater starts AutoRefreshHDR with `--skip-config-editor` before reopening ConfigEditor. This prevents the core's normal tray startup from racing with the editor launch.
- A failed automatic startup check is silent. A failed manual check reports the error to the user.

## Release requirements

- Releases must be stable published GitHub Releases and include the correctly named ZIP asset with the SHA-256 digest exposed by the GitHub Releases API.
- Run `scripts/publish-release.ps1` to produce the complete ZIP. Attach `releases/AutoRefreshHDR-vx.y.z.zip` to the matching GitHub Release; the script does not publish it to GitHub.
- Existing installations without update-checking support must install the first updater-enabled release manually. Later versions can update through the ConfigEditor.

## Related files

- [`src/UpdateCore/GitHubUpdateService.cs`](../../src/UpdateCore/GitHubUpdateService.cs)
- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`src/Updater/UpdateForm.cs`](../../src/Updater/UpdateForm.cs)
