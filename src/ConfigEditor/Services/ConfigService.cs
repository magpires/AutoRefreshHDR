using System.Diagnostics;
using System.Text;
using System.Text.Json;
using Shared.Models;
using Shared.Services;

namespace ConfigEditor.Services;

public class ConfigService
{
    public DisplayConfig LoadConfig(string path)
    {
        var json = File.ReadAllText(path, Encoding.UTF8);
        var options = new JsonSerializerOptions
        {
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            PropertyNameCaseInsensitive = true
        };

        var config = JsonSerializer.Deserialize<DisplayConfig>(json, options) ?? new DisplayConfig();
        return config;
    }

    public void SaveConfig(string path, DisplayConfig config)
    {
        var options = new JsonSerializerOptions
        {
            WriteIndented = true
        };
        var json = JsonSerializer.Serialize(config, options);
        File.WriteAllText(path, json, Encoding.UTF8);
    }
    
    public void CreateEmptyConfig(string path)
    {
        var emptyConfig = new DisplayConfig
        {
            ProgramDisplayConfigs = new List<ProgramDisplayConfig>(),
            UseAutoRefreshRate = true,
            UseAutoHdr = true,
            UseBrightnessLevel = true
        };
        SaveConfig(path, emptyConfig);
    }

    public void RestartMainApp(string configPath)
    {
        var autoRefreshDir = Path.GetDirectoryName(configPath) ?? AppContext.BaseDirectory;
        RestartMainAppAsync(autoRefreshDir).GetAwaiter().GetResult();
    }

    public async Task RestartMainAppAsync(string baseDirectory)
    {
        var executablePath = Path.Combine(baseDirectory, MainAppExecutableName);
        if (!File.Exists(executablePath))
            throw new FileNotFoundException($"{MainAppExecutableName} not found in {baseDirectory}", executablePath);

        await StopMainAppAsync(baseDirectory);

        var startInfo = new ProcessStartInfo
        {
            FileName = executablePath,
            WorkingDirectory = baseDirectory,
            UseShellExecute = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {MainAppExecutableName}.");
    }

    public async Task StopMainAppAsync(string baseDirectory)
    {
        var expectedPath = Path.GetFullPath(Path.Combine(baseDirectory, MainAppExecutableName));
        foreach (var process in Process.GetProcessesByName(MainAppProcessName))
        {
            using (process)
            {
                string? processPath;
                try
                {
                    processPath = process.MainModule?.FileName;
                }
                catch (InvalidOperationException)
                {
                    continue;
                }
                catch (System.ComponentModel.Win32Exception)
                {
                    continue;
                }

                if (processPath is null || !string.Equals(
                        Path.GetFullPath(processPath), expectedPath, StringComparison.OrdinalIgnoreCase))
                    continue;

                try
                {
                    using var shutdownEvent = EventWaitHandle.OpenExisting(UpdateShutdownSignal.GetEventName(process.Id));
                    shutdownEvent.Set();
                    await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                }
                catch (WaitHandleCannotBeOpenedException)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
                catch (TimeoutException)
                {
                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
            }
        }
    }

    private const string MainAppProcessName = "AutoRefreshHDR";
    private const string MainAppExecutableName = "AutoRefreshHDR.exe";

    /// <summary>
    ///     Starts AutoRefreshHDR.exe when no AutoRefreshHDR process is running in Windows.
    /// </summary>
    /// <returns>True if AutoRefreshHDR.exe was started; false if it is already running or missing.</returns>
    public bool EnsureMainAppRunning(string? baseDirectory = null)
    {
        var targetDirectory = string.IsNullOrWhiteSpace(baseDirectory)
            ? AppContext.BaseDirectory
            : baseDirectory;

        return EnsureMainAppRunning(targetDirectory, IsMainAppRunning, StartMainApp);
    }

    internal bool EnsureMainAppRunning(
        string baseDirectory,
        Func<bool> isMainAppRunning,
        Action<string> startMainApp)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(baseDirectory);
        ArgumentNullException.ThrowIfNull(isMainAppRunning);
        ArgumentNullException.ThrowIfNull(startMainApp);

        if (isMainAppRunning())
            return false;

        var executablePath = Path.Combine(baseDirectory, MainAppExecutableName);
        if (!File.Exists(executablePath))
            return false;

        startMainApp(executablePath);
        return true;
    }

    private static bool IsMainAppRunning()
    {
        var processes = Process.GetProcessesByName(MainAppProcessName);
        try
        {
            return processes.Length > 0;
        }
        finally
        {
            foreach (var process in processes)
                process.Dispose();
        }
    }

    private static void StartMainApp(string executablePath)
    {
        var workingDirectory = Path.GetDirectoryName(executablePath) ?? AppContext.BaseDirectory;
        var startInfo = new ProcessStartInfo(executablePath)
        {
            WorkingDirectory = workingDirectory,
            UseShellExecute = true
        };

        using var process = Process.Start(startInfo)
            ?? throw new InvalidOperationException($"Could not start {MainAppExecutableName}.");
    }
}
