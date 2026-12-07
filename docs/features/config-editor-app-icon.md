# AutoRefreshHDR Application Icon and ConfigEditor Integration

## Summary

Added a dedicated multi-resolution application icon (`assets/AutoRefreshHDR.ico`) and its editable vector source (`assets/AutoRefreshHDR.svg`), and configured `ConfigEditor` to use it as both its Windows executable icon and main window/taskbar icon.

## Details

- **Vector source & multi-resolution ICO:** `assets/AutoRefreshHDR.svg` depicts a stylized display inside a dark Windows 11-style rounded badge with dual cyan/amber refresh arcs and a central HDR burst. `assets/AutoRefreshHDR.ico` bundles `16x16`, `24x24`, `32x32`, `48x48`, `64x64`, `128x128` (32bpp ARGB DIB), and `256x256` (PNG) frames.
- **Executable icon:** `ConfigEditor.csproj` sets `<ApplicationIcon>` to `..\..\assets\AutoRefreshHDR.ico` so `ConfigEditor.exe` displays the icon in Windows Explorer and shortcuts.
- **Window & taskbar icon:** `ConfigEditor.csproj` embeds `AutoRefreshHDR.ico` as `ConfigEditor.AutoRefreshHDR.ico`, and `ConfigEditorForm` loads it via `LoadAppIcon()` for `Form.Icon` and disposes it when the form closes.

## Related files

- [`assets/AutoRefreshHDR.ico`](../../assets/AutoRefreshHDR.ico)
- [`assets/AutoRefreshHDR.svg`](../../assets/AutoRefreshHDR.svg)
- [`src/ConfigEditor/ConfigEditor.csproj`](../../src/ConfigEditor/ConfigEditor.csproj)
- [`src/ConfigEditor/ConfigEditorForm.cs`](../../src/ConfigEditor/ConfigEditorForm.cs)
- [`tests/AutoRefreshHDR.ConfigEditor.Tests/AppIconTests.cs`](../../tests/AutoRefreshHDR.ConfigEditor.Tests/AppIconTests.cs)
