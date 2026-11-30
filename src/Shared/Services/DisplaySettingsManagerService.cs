using System.Diagnostics;
using System.Runtime.InteropServices;
using static Shared.Models.DisplaySettingsManager;

namespace Shared.Services;

public abstract class DisplaySettingsManagerService
{
    public static string NormalizeProcessName(string? processName)
    {
        if (string.IsNullOrWhiteSpace(processName)) return string.Empty;

        var fileName = Path.GetFileName(processName.Trim());
        return fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? fileName[..^4]
            : fileName;
    }

    [DllImport("user32.dll", CharSet = CharSet.Ansi)]
    private static extern bool EnumDisplaySettings(string? deviceName, int modeNum, ref DEVMODE devMode);

    [DllImport("user32.dll")]
    private static extern int ChangeDisplaySettings(ref DEVMODE devMode, int flags);
    
    private const int MonitorDefaulttoprimary = 1;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetMonitorBrightness(IntPtr hMonitor,
        out uint pdwMinimumBrightness,
        out uint pdwCurrentBrightness,
        out uint pdwMaximumBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool SetMonitorBrightness(IntPtr hMonitor, uint dwNewBrightness);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(
        IntPtr hMonitor, out uint pdwNumberOfPhysicalMonitors);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool GetPhysicalMonitorsFromHMONITOR(
        IntPtr hMonitor, uint dwPhysicalMonitorArraySize, [Out] PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [DllImport("dxva2.dll", SetLastError = true)]
    private static extern bool DestroyPhysicalMonitors(
        uint dwPhysicalMonitorArraySize, PHYSICAL_MONITOR[] pPhysicalMonitorArray);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
    private struct PHYSICAL_MONITOR
    {
        public IntPtr hPhysicalMonitor;

        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)]
        public string szPhysicalMonitorDescription;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetWindowRect(IntPtr hwnd, out RECT lpRect);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left, Top, Right, Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MONITORINFO
    {
        public int cbSize;
        public RECT rcMonitor;
        public RECT rcWork;
        public uint dwFlags;
    }

    /// <summary>
    ///     Tries to get the current refresh rate of the monitor without showing error dialogs.
    /// </summary>
    public static bool TryGetCurrentRefreshRate(out uint refreshRate)
    {
        var dm = new DEVMODE
        {
            dmSize = (short)Marshal.SizeOf(typeof(DEVMODE))
        };
        
        if (EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm) && dm.dmDisplayFrequency > 0)
        {
            refreshRate = dm.dmDisplayFrequency;
            return true;
        }

        refreshRate = 0;
        return false;
    }

    /// <summary>
    ///     Returns the current refresh rate of the monitor.
    /// </summary>
    public static uint GetCurrentRefreshRate()
    {
        if (TryGetCurrentRefreshRate(out var refreshRate))
            return refreshRate;

        MessageBox.Show("Error getting current refresh rate", "Error getting current refresh rate",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
        return 0;
    }

    /// <summary>
    ///     Changes the refresh rate to the specified value.
    /// </summary>
    /// <param name="newRefreshRate">The new refresh rate (Hz) chosen.</param>
    public static void SetRefreshRate(uint newRefreshRate)
    {
        var dm = new DEVMODE
        {
            dmSize = (short)Marshal.SizeOf(typeof(DEVMODE))
        };

        if (!EnumDisplaySettings(null, ENUM_CURRENT_SETTINGS, ref dm))
            throw new Exception("Unable to get video settings.");

        dm.dmDisplayFrequency = newRefreshRate;
        dm.dmFields |= DM_DISPLAYFREQUENCY;

        var result = ChangeDisplaySettings(ref dm, CDS_TEST);
        if (result == DISP_CHANGE_SUCCESSFUL)
        {
            result = ChangeDisplaySettings(ref dm, CDS_UPDATEREGISTRY);

            if (result == DISP_CHANGE_SUCCESSFUL)
            {
            }
            else if (result == DISP_CHANGE_RESTART)
            {
                MessageBox.Show(
                    "The change has been applied, but you must restart your computer for it to take effect.",
                    "Information", MessageBoxButtons.OK, MessageBoxIcon.Exclamation);
            }
            else
            {
                MessageBox.Show($"Failed to change refresh rate. Error code: {result}", "Error changing refresh rate",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
        else
        {
            MessageBox.Show($"The refresh rate {newRefreshRate} Hz is not supported.", "Error changing refresh rate",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>
    ///     Enable HDR via hdr_switch_tray.
    /// </summary>
    public static void HdrSwitchOn()
    {
        var pathToHdrSwitchTry = Path.Combine(AppContext.BaseDirectory, "Utils", "hdr_switch_tray.exe");

        using (Process.Start(pathToHdrSwitchTry))
        {
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = pathToHdrSwitchTry,
            Arguments = "hdr",
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        using (var process = Process.Start(startInfo) ?? new Process())
        {
            var output = process.StandardOutput.ReadToEnd();
            var error = output.Contains("Error") ? output : "";

            if (!string.IsNullOrEmpty(error))
                MessageBox.Show(error, "Error switching HDR", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>
    ///     Disable HDR when shutting down the hdr switch tray.
    /// </summary>
    public static void HdrSwitchOff()
    {
        foreach (var proc in Process.GetProcessesByName("hdr_switch_tray")) proc.Kill();
    }

    /// <summary>
    ///     Tries to get the current brightness of the monitor as a percentage (0–100) without throwing.
    /// </summary>
    public static bool TryGetCurrentBrightness(out uint brightnessPercentage)
    {
        brightnessPercentage = 0;
        var hMonitor = MonitorFromWindow(IntPtr.Zero, MonitorDefaulttoprimary);

        if (!GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var numberOfMonitors) || numberOfMonitors <= 0)
            return false;

        var physicalMonitors = new PHYSICAL_MONITOR[numberOfMonitors];

        if (!GetPhysicalMonitorsFromHMONITOR(hMonitor, numberOfMonitors, physicalMonitors))
            return false;

        try
        {
            foreach (var monitor in physicalMonitors)
            {
                if (!GetMonitorBrightness(monitor.hPhysicalMonitor, out var min, out var current, out var max))
                    continue;

                if (max <= min) continue;

                brightnessPercentage = (uint)Math.Round((double)(current - min) / (max - min) * 100);
                return true;
            }
        }
        finally
        {
            DestroyPhysicalMonitors(numberOfMonitors, physicalMonitors);
        }

        return false;
    }

    /// <summary>
    ///     Returns the current brightness of the monitor as a percentage (0–100).
    /// </summary>
    public static uint GetCurrentBrightness()
    {
        return TryGetCurrentBrightness(out var brightness) ? brightness : 0;
    }
    
    /// <summary>
    ///     Changes the brightness to the specified percentage (0–100).
    /// </summary>
    /// <param name="brightnessPercentage">The new brightness chosen (percentage).</param>
    public static void SetBrightness(uint brightnessPercentage)
    {
        var hMonitor = MonitorFromWindow(IntPtr.Zero, MonitorDefaulttoprimary);

        if (GetNumberOfPhysicalMonitorsFromHMONITOR(hMonitor, out var numberOfMonitors) == false ||
            numberOfMonitors <= 0) return;

        var physicalMonitors = new PHYSICAL_MONITOR[numberOfMonitors];

        if (GetPhysicalMonitorsFromHMONITOR(hMonitor, numberOfMonitors, physicalMonitors) == false) return;

        foreach (var monitor in physicalMonitors)
        {
            if (GetMonitorBrightness(monitor.hPhysicalMonitor, out var min, out var current, out var max) == false) 
                continue;

            var realBrightness = min + brightnessPercentage * (max - min) / 100;

            SetMonitorBrightness(monitor.hPhysicalMonitor, realBrightness);
        }

        DestroyPhysicalMonitors(numberOfMonitors, physicalMonitors);
    }

    /// <summary>
    ///     Returns true if any window of the given process covers the entire screen area of its monitor.
    /// </summary>
    /// <param name="processName">The process name (with or without .exe extension).</param>
    public static bool IsProcessFullscreen(string processName)
    {
        var cleanName = NormalizeProcessName(processName);
        if (string.IsNullOrWhiteSpace(cleanName)) return false;

        var processes = Process.GetProcessesByName(cleanName);

        try
        {
            foreach (var process in processes)
            {
                var hwnd = process.MainWindowHandle;
                if (hwnd == IntPtr.Zero) continue;

                if (!GetWindowRect(hwnd, out var windowRect)) continue;

                var hMonitor = MonitorFromWindow(hwnd, MonitorDefaulttoprimary);
                var monitorInfo = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };

                if (!GetMonitorInfo(hMonitor, ref monitorInfo)) continue;

                var screen = monitorInfo.rcMonitor;

                if (windowRect.Left <= screen.Left &&
                    windowRect.Top <= screen.Top &&
                    windowRect.Right >= screen.Right &&
                    windowRect.Bottom >= screen.Bottom)
                {
                    return true;
                }
            }

            return false;
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }
}
