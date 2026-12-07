# AutoRefreshHDR

AutoRefreshHDR automatically changes selected display settings while configured applications are running. Create a profile for a game or application, then the background app can switch the refresh rate, HDR, and monitor brightness when that program starts. It restores the refresh rate and brightness it recorded when the program closes. Profiles can also be limited to fullscreen use.

## Features

- Set a refresh rate for each configured program.
- Enable HDR for selected programs.
- Set monitor brightness from 0% to 100% per program.
- Enable or disable automatic refresh rate, HDR, and brightness control globally.
- Mark profiles as active or inactive.
- Apply a profile only while its program is fullscreen (SDR profiles only).
- Edit settings with the Config Editor instead of editing JSON by hand.

## Requirements

- Windows 11 version 22H2 (build 22621) or later, x64.
- [.NET 10 Desktop Runtime for Windows x64](https://dotnet.microsoft.com/en-us/download/dotnet/10.0). Choose **Desktop Runtime**, not the SDK. The release is framework-dependent, so this runtime must be installed separately.
- A monitor and graphics setup that support the refresh rate and HDR modes you select. Brightness control requires a monitor that supports DDC/CI.

## Installation and first launch

1. Download and extract the release archive to a folder of your choice.
2. Keep the extracted folder structure intact, including the `Utils` subfolder. `Utils/hdr_switch_tray.exe` is required for HDR switching.
3. Open `ConfigEditor.exe` to configure your profiles.
4. Click **Save & Restart**. This saves `appsettings.json` and starts or restarts `AutoRefreshHDR.exe`.

The Config Editor and AutoRefreshHDR use the `appsettings.json` file beside the executables. The release also includes `RestartAutoRefreshHDR.bat`, which the editor uses to restart the background app.

The Config Editor checks for stable updates in the background when it opens. If a newer release is available, you can install it immediately or choose **Remind me later**. Updates replace the application bundle and preserve your existing `appsettings.json`. You can also check manually from **Help > About...**. Existing installations must install the first update-enabled release manually once.

<!-- TODO: Add a screenshot of the extracted release folder showing ConfigEditor.exe, AutoRefreshHDR.exe, appsettings.json, the batch files, and the Utils subfolder. Save it as imgs/readme/release-folder.png. -->
![Extracted release folder structure](imgs/readme/release-folder.png)

## Configure profiles

The Config Editor has global controls at the top and a per-program profile grid below them.

- **Use Auto Refresh Rate**: apply each active profile's refresh rate.
- **Use Auto HDR**: enable HDR for profiles with HDR checked.
- **Use Brightness Level**: apply each active profile's brightness value.
- **Active**: enable or disable an individual profile without deleting it.
- **Program Name**: the process executable name, such as `game.exe`.
- **Refresh (Hz)**: the requested refresh rate. Use a mode supported by your display and graphics hardware.
- **HDR**: request HDR for the program. When HDR is enabled, **Only Fullscreen** is disabled in the editor.
- **Brightness (0-100)**: requested brightness percentage. DDC/CI support is required.
- **Only Fullscreen**: apply the profile only while the program's window covers the full monitor. When it leaves fullscreen, the app restores the recorded refresh rate and brightness while the program remains open.

Use **+ Add** to create a blank profile and enter the process name. This is useful for Store apps when you know their process name. Use **+ Add File...** to select a conventional `.exe`; the editor adds its file name to the profile. New profiles are filled with the current refresh rate and brightness when those values can be read. If the editor cannot read them, it uses 60 Hz and 50% as starting values. Use **- Remove** to delete the selected profile.

<!-- TODO: Add a screenshot of ConfigEditor showing the global settings and the per-program grid with its column names. Save it as imgs/readme/config-editor.png. -->
![Config Editor](imgs/readme/config-editor.png)

<!-- TODO: Add a screenshot showing the Only Fullscreen cell disabled for an HDR profile, including its tooltip. Save it as imgs/readme/hdr-fullscreen-lock.png. -->
![Only Fullscreen is unavailable for HDR profiles](imgs/readme/hdr-fullscreen-lock.png)

### Example configuration

The Config Editor creates and maintains `appsettings.json`. Most users should configure profiles in the editor. A profile has this shape:

```json
{
  "ProgramDisplayConfigs": [
    {
      "ProgramName": "game.exe",
      "RefreshRate": 144,
      "Hdr": true,
      "BrightnessLevel": 75,
      "Active": true,
      "OnlyWhenFullscreen": false
    },
    {
      "ProgramName": "video-player.exe",
      "RefreshRate": 60,
      "Hdr": false,
      "BrightnessLevel": 50,
      "Active": true,
      "OnlyWhenFullscreen": true
    }
  ],
  "UseAutoRefreshRate": true,
  "UseAutoHDR": true,
  "UseBrightnessLevel": true
}
```

Set a profile value to `null` if you do not want that profile to change the corresponding refresh rate or brightness. The global switches determine whether the corresponding setting is managed at all. Save changes in the editor to apply them; **Save & Restart** restarts the background app with the updated configuration.

## Starting with Windows

To launch AutoRefreshHDR when you sign in, create a shortcut to `AutoRefreshHDR.exe` in your Windows Startup folder. Press `Win + R`, enter `shell:startup`, and press Enter to open the Startup folder for your user. Add the shortcut there. When AutoRefreshHDR starts, it also starts ConfigEditor in tray-only mode if ConfigEditor is not already running. Use the tray icon's **Open ConfigEditor** command to show the editor.

## Stop or restart AutoRefreshHDR

- Run `RestartAutoRefreshHDR.bat` to restart the background app after making a manual configuration change.
- Run `KillAutoRefreshHDR.bat` to stop it without restarting. Launch `AutoRefreshHDR.exe` to start it again.

## Notes and limitations

- AutoRefreshHDR does not overclock a display. It can only select refresh rates supported by the display and graphics hardware.
- Brightness control uses DDC/CI and may not be available on every monitor. The app reads and changes brightness on the primary monitor.
- Windows Dynamic Refresh Rate can conflict with an app-controlled refresh rate. If refresh-rate changes do not behave as expected, turn off Dynamic Refresh Rate in Windows or disable **Use Auto Refresh Rate** in the Config Editor.
- **Only Fullscreen** is intended for SDR profiles. The Config Editor clears and disables this option when HDR is enabled.
- HDR switching uses [`hdr_switch_tray`](https://github.com/bradgearon/hdr-switch), which is included in the release under `Utils/`.

## Credits

AutoRefreshHDR uses [`hdr_switch_tray`](https://github.com/bradgearon/hdr-switch) to switch Windows HDR. Thanks to its developers and contributors.
