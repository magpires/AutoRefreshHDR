using System.Diagnostics;
using System.Runtime.Versioning;
using Shared.Models;
using Shared.Services;
using Hanssens.Net;
using Microsoft.Extensions.Configuration;

namespace AutoRefreshHDR;

[SupportedOSPlatform("windows10.0.22621.0")]
internal abstract class Program
{
    private static void Main(string[] args)
    {
        var processCount = 0;

        const int millisecondsToSetbrightness = 2000;

        try
        {
            Process.GetCurrentProcess().PriorityClass = ProcessPriorityClass.Idle;
            using var updateShutdownEvent = new EventWaitHandle(
                false,
                EventResetMode.AutoReset,
                UpdateShutdownSignal.GetEventName(Environment.ProcessId));

            var configuration = new ConfigurationBuilder()
                .AddJsonFile("appsettings.json", false, true)
                .Build();

            var displayConfig = configuration.Get<DisplayConfig>() ?? new DisplayConfig();

            if (displayConfig is { UseAutoRefreshRate: false, UseAutoHdr: false, UseBrightnessLevel: false })
                Environment.Exit(0);

            if (!args.Contains("--skip-config-editor", StringComparer.OrdinalIgnoreCase))
                EnsureConfigEditorTrayRunning();
            
            var currentRefreshRate = DisplaySettingsManagerService.GetCurrentRefreshRate();
            var currentBrightnessLevel = DisplaySettingsManagerService.GetCurrentBrightness();
            var currentRefreshRatePersisted = GetCurrentRefreshRatePersisted();
            var currentBrightnessLevelPersisted = GetCurrentBrightnessLevelPersisted();

            if (displayConfig.UseAutoRefreshRate &&
                currentRefreshRatePersisted is not null &&
                currentRefreshRatePersisted != currentRefreshRate)
            {
                DisplaySettingsManagerService.SetRefreshRate(currentRefreshRatePersisted.Value);
                PersistCurrentRefreshRate(null);
            }
            
            if (displayConfig.UseBrightnessLevel &&
                currentBrightnessLevelPersisted is not null &&
                currentBrightnessLevelPersisted != currentBrightnessLevel)
            {
                DisplaySettingsManagerService.SetBrightness(currentBrightnessLevelPersisted.Value);
                PersistCurrentBrightnessLevel(null);
            }

            var hdrActivated = false;
            var refreshRateChange = false;
            var brightnessLevelChange = false;
            var fullscreenConfigs = displayConfig.ProgramDisplayConfigs
                .Where(p => p is { Active: true, OnlyWhenFullscreen: true } &&
                            !string.IsNullOrWhiteSpace(p.ProgramName))
                .ToArray();
            
            while (true)
            {
                if (updateShutdownEvent.WaitOne(0))
                {
                    RestoreDisplaySettings(displayConfig, hdrActivated, refreshRateChange, brightnessLevelChange, currentRefreshRate, currentBrightnessLevel);
                    return;
                }

                while (processCount == GetProcessCount() && !HasAnyFullscreenProgram(fullscreenConfigs))
                {
                    if (updateShutdownEvent.WaitOne(1000))
                    {
                        RestoreDisplaySettings(displayConfig, hdrActivated, refreshRateChange, brightnessLevelChange, currentRefreshRate, currentBrightnessLevel);
                        return;
                    }
                }

                processCount = GetProcessCount();

                foreach (var programDisplayConfig in displayConfig.ProgramDisplayConfigs)
                {
                    var configuredProgramName = programDisplayConfig.ProgramName;
                    if (programDisplayConfig.Active == false ||
                        string.IsNullOrWhiteSpace(configuredProgramName))
                        continue;

                    var processName = DisplaySettingsManagerService.NormalizeProcessName(configuredProgramName);
                    if (Process.GetProcessesByName(processName).Length == 0) continue;

                    if (programDisplayConfig.OnlyWhenFullscreen &&
                        !DisplaySettingsManagerService.IsProcessFullscreen(configuredProgramName))
                        continue;
                    
                    currentRefreshRate = DisplaySettingsManagerService.GetCurrentRefreshRate();
                    currentBrightnessLevel = DisplaySettingsManagerService.GetCurrentBrightness();

                    if (displayConfig.UseAutoRefreshRate &&
                        programDisplayConfig.RefreshRate is not null &&
                        currentRefreshRate != programDisplayConfig.RefreshRate)
                    {
                        PersistCurrentRefreshRate(currentRefreshRate);
                        DisplaySettingsManagerService.SetRefreshRate(programDisplayConfig.RefreshRate.Value);
                        refreshRateChange = true;
                    }

                    if (displayConfig.UseAutoHdr && programDisplayConfig.Hdr && hdrActivated == false)
                    {
                        DisplaySettingsManagerService.HdrSwitchOn();
                        hdrActivated = true;
                    }

                    if (displayConfig.UseBrightnessLevel &&
                        programDisplayConfig.BrightnessLevel is not null &&
                        currentBrightnessLevel != programDisplayConfig.BrightnessLevel)
                    {
                        if (refreshRateChange || hdrActivated)
                            Thread.Sleep(millisecondsToSetbrightness);
                        
                        PersistCurrentBrightnessLevel(currentBrightnessLevel);
                        DisplaySettingsManagerService.SetBrightness(programDisplayConfig.BrightnessLevel.Value);
                        brightnessLevelChange = true;
                    }

                    while (Process.GetProcessesByName(processName).Length != 0)
                    {
                        if (updateShutdownEvent.WaitOne(0))
                        {
                            RestoreDisplaySettings(displayConfig, hdrActivated, refreshRateChange, brightnessLevelChange, currentRefreshRate, currentBrightnessLevel);
                            return;
                        }

                        if (programDisplayConfig.OnlyWhenFullscreen &&
                            !DisplaySettingsManagerService.IsProcessFullscreen(configuredProgramName))
                        {
                            // Process is running but exited fullscreen → restore immediately
                            if (displayConfig.UseAutoHdr && hdrActivated)
                                DisplaySettingsManagerService.HdrSwitchOff();

                            if (displayConfig.UseAutoRefreshRate && refreshRateChange)
                                DisplaySettingsManagerService.SetRefreshRate(currentRefreshRate);

                            if (displayConfig.UseBrightnessLevel && brightnessLevelChange)
                            {
                                if (refreshRateChange || hdrActivated)
                                    Thread.Sleep(millisecondsToSetbrightness);

                                DisplaySettingsManagerService.SetBrightness(currentBrightnessLevel);
                            }

                            DeleteLocalStorage();
                            hdrActivated = false;
                            refreshRateChange = false;
                            brightnessLevelChange = false;
                            break;
                        }

                        if (updateShutdownEvent.WaitOne(1000))
                        {
                            RestoreDisplaySettings(displayConfig, hdrActivated, refreshRateChange, brightnessLevelChange, currentRefreshRate, currentBrightnessLevel);
                            return;
                        }
                    }
                        
                    if (hdrActivated == false && refreshRateChange == false && brightnessLevelChange == false) continue;

                    if (displayConfig.UseAutoHdr && hdrActivated)
                        DisplaySettingsManagerService.HdrSwitchOff();

                    if (displayConfig.UseAutoRefreshRate && refreshRateChange)
                        DisplaySettingsManagerService.SetRefreshRate(currentRefreshRate);

                    if (displayConfig.UseBrightnessLevel && brightnessLevelChange)
                    {
                        if (refreshRateChange || hdrActivated)
                            Thread.Sleep(millisecondsToSetbrightness);
                        
                        DisplaySettingsManagerService.SetBrightness(currentBrightnessLevel);
                    }
                    
                    DeleteLocalStorage();

                    hdrActivated = false;
                    refreshRateChange = false;
                    brightnessLevelChange = false;
                }
            }
        }
        catch (Exception e)
        {
            MessageBox.Show(e.Message, "Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private static void RestoreDisplaySettings(
        DisplayConfig displayConfig,
        bool hdrActivated,
        bool refreshRateChange,
        bool brightnessLevelChange,
        uint currentRefreshRate,
        uint currentBrightnessLevel)
    {
        if (displayConfig.UseAutoHdr && hdrActivated)
            DisplaySettingsManagerService.HdrSwitchOff();

        if (displayConfig.UseAutoRefreshRate && refreshRateChange)
            DisplaySettingsManagerService.SetRefreshRate(currentRefreshRate);

        if (displayConfig.UseBrightnessLevel && brightnessLevelChange)
        {
            if (refreshRateChange || hdrActivated)
                Thread.Sleep(2000);

            DisplaySettingsManagerService.SetBrightness(currentBrightnessLevel);
        }

        DeleteLocalStorage();
    }

    /// <summary>
    ///     Gets the current refresh rate persisted in LocalStorage.
    /// </summary>
    private static uint? GetCurrentRefreshRatePersisted()
    {
        using var storage = new LocalStorage();
        if (storage.Count <= 0) return null;

        string? refreshRatetring;
        
        try
        {
            refreshRatetring = storage.Get("refreshRate").ToString();
        }
        catch (Exception)
        {
            return null;
        }
        
        if (uint.TryParse(refreshRatetring, out var value))
            return value;

        return null;
    }

    /// <summary>
    ///     Persists the current refresh rate in LocalStorage.
    /// </summary>
    /// <param name="currentRefreshRate">The current refresh rate of the monitor.</param>
    private static void PersistCurrentRefreshRate(uint? currentRefreshRate)
    {
        using var storage = new LocalStorage();

        if (currentRefreshRate is null)
        {
            storage.Remove("refreshRate");
        }
        else
        {
            storage.Store("refreshRate", currentRefreshRate.Value);
        }

        storage.Persist();
    }

    /// <summary>
    ///     Gets the current brightness level persisted in LocalStorage.
    /// </summary>
    private static uint? GetCurrentBrightnessLevelPersisted()
    {
        using var storage = new LocalStorage();
        if (storage.Count <= 0) return null;

        string? brightnessLevel;
        
        try
        {
            brightnessLevel = storage.Get("brightnessLevel").ToString();
        }
        catch (Exception)
        {
            return null;
        }
        
        if (uint.TryParse(brightnessLevel, out var value))
            return value;

        return null;
    }

    /// <summary>
    ///     Persists the current brightness level in LocalStorage.
    /// </summary>
    /// <param name="currentBrightnessLevel">The current brightness level of the monitor.</param>
    private static void PersistCurrentBrightnessLevel(uint? currentBrightnessLevel)
    {
        using var storage = new LocalStorage();

        if (currentBrightnessLevel is null)
        {
            storage.Remove("brightnessLevel");
        }
        else
        {
            storage.Store("brightnessLevel", currentBrightnessLevel.Value);
        }

        storage.Persist();
    }

    /// <summary>
    ///     Deletes the LocalStorage.
    /// </summary>
    private static void DeleteLocalStorage()
    {
        using var storage = new LocalStorage();
        storage.Clear();
    }

    /// <summary>
    ///     Returns true if any active fullscreen-only configured program is currently in fullscreen.
    /// </summary>
    private static bool HasAnyFullscreenProgram(ProgramDisplayConfig[] fullscreenConfigs)
    {
        foreach (var config in fullscreenConfigs)
        {
            if (DisplaySettingsManagerService.IsProcessFullscreen(config.ProgramName))
                return true;
        }

        return false;
    }

    /// <summary>
    ///     Returns the total number of running OS processes and disposes the process handles.
    /// </summary>
    private static int GetProcessCount()
    {
        var processes = Process.GetProcesses();
        var count = processes.Length;

        foreach (var process in processes)
            process.Dispose();

        return count;
    }

    private static void EnsureConfigEditorTrayRunning()
    {
        var editorProcesses = Process.GetProcessesByName("ConfigEditor");
        try
        {
            if (editorProcesses.Length > 0)
                return;
        }
        finally
        {
            foreach (var process in editorProcesses)
                process.Dispose();
        }

        var editorPath = Path.Combine(AppContext.BaseDirectory, "ConfigEditor.exe");
        if (!File.Exists(editorPath))
            return;

        var startInfo = new ProcessStartInfo(editorPath)
        {
            WorkingDirectory = AppContext.BaseDirectory,
            UseShellExecute = true
        };
        startInfo.ArgumentList.Add("--tray");

        try
        {
            using var editorProcess = Process.Start(startInfo);
        }
        catch (System.ComponentModel.Win32Exception ex)
        {
            MessageBox.Show(
                $"Could not start ConfigEditor in the system tray: {ex.Message}",
                "AutoRefreshHDR Startup",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }
}
