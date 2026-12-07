using System.ComponentModel;
using System.Diagnostics;
using Shared.Services;
using UpdateCore;

namespace AutoRefreshHDR.Updater;

internal sealed class UpdateForm : Form
{
    private readonly UpdaterOptions _options;
    private readonly Label _statusLabel;
    private readonly Label _fileLabel;
    private readonly ProgressBar _progressBar;

    public UpdateForm(UpdaterOptions options)
    {
        _options = options;
        Text = "Installing update";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = new Size(480, 150);

        _statusLabel = new Label { Text = "Preparing update...", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _fileLabel = new Label { Text = string.Empty, Dock = DockStyle.Fill, AutoEllipsis = true, TextAlign = ContentAlignment.MiddleLeft };
        _progressBar = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(18),
            ColumnCount = 1,
            RowCount = 3,
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 28),
                new RowStyle(SizeType.Absolute, 26),
                new RowStyle(SizeType.Percent, 100)
            }
        };
        layout.Controls.Add(_statusLabel, 0, 0);
        layout.Controls.Add(_fileLabel, 0, 1);
        layout.Controls.Add(_progressBar, 0, 2);
        Controls.Add(layout);

        Shown += async (_, _) => await RunUpdateAsync();
        FormClosing += PreventClosing;
    }

    private async Task RunUpdateAsync()
    {
        try
        {
            _statusLabel.Text = "Waiting for ConfigEditor to close...";
            await WaitForProcessExitAsync(_options.EditorProcessId);

            if (!_options.ElevatedRelaunch && !CanWriteInstallDirectory())
            {
                await RelaunchElevatedAsync();
                return;
            }

            _statusLabel.Text = "Stopping AutoRefreshHDR...";
            await StopMainAppAsync();

            _statusLabel.Text = "Applying update...";
            var progress = new Progress<InstallProgress>(updateProgress =>
            {
                _fileLabel.Text = updateProgress.CurrentFile;
                _progressBar.Value = updateProgress.Percentage;
            });
            try
            {
                await Task.Run(() => UpdateInstaller.Apply(_options.PackageDirectory, _options.InstallDirectory, progress));
            }
            catch (UnauthorizedAccessException) when (!_options.ElevatedRelaunch)
            {
                await RelaunchElevatedAsync();
                return;
            }

            _progressBar.Value = 100;
            _statusLabel.Text = "Update installed. Restarting applications...";

            if (!_options.ElevatedRelaunch)
                await RestartApplicationsAsync();

            Environment.ExitCode = 0;
            await Task.Delay(700);
            CloseWindow();
        }
        catch (Exception ex)
        {
            _statusLabel.Text = "Update failed. Restoring the previous version...";
            if (!_options.ElevatedRelaunch)
                await RestartApplicationsSafelyAsync();

            MessageBox.Show(this, ex.Message, "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
            CloseWindow();
        }
    }

    private async Task RelaunchElevatedAsync()
    {
        _statusLabel.Text = "Administrator permission is required. Waiting for UAC...";
        _progressBar.Style = ProgressBarStyle.Marquee;

        try
        {
            var executablePath = Environment.ProcessPath ?? throw new InvalidOperationException("The updater executable path is unavailable.");
            var startInfo = new ProcessStartInfo
            {
                FileName = executablePath,
                UseShellExecute = true,
                Verb = "runas",
                WorkingDirectory = _options.PackageDirectory
            };
            foreach (var argument in _options.ToArguments(elevatedRelaunch: true))
                startInfo.ArgumentList.Add(argument);

            using var elevatedProcess = Process.Start(startInfo) ?? throw new InvalidOperationException("The elevated updater could not be started.");
            await elevatedProcess.WaitForExitAsync();
            if (elevatedProcess.ExitCode != 0)
                throw new InvalidOperationException("The elevated updater could not apply the update.");

            _statusLabel.Text = "Update installed. Restarting applications...";
            await RestartApplicationsAsync();
            Environment.ExitCode = 0;
        }
        catch (Win32Exception ex) when (ex.NativeErrorCode == 1223)
        {
            _statusLabel.Text = "Administrator permission was cancelled. The installed version was not changed.";
            await RestartApplicationsSafelyAsync();
            MessageBox.Show(this, "Administrator permission was cancelled. The update was not installed.", "Update cancelled", MessageBoxButtons.OK, MessageBoxIcon.Information);
            Environment.ExitCode = 1;
        }
        catch (Exception ex)
        {
            await RestartApplicationsSafelyAsync();
            MessageBox.Show(this, ex.Message, "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
        }

        await Task.Delay(700);
        CloseWindow();
    }

    private bool CanWriteInstallDirectory()
    {
        var probePath = Path.Combine(_options.InstallDirectory, $".update-access-{Guid.NewGuid():N}.tmp");
        try
        {
            using (File.Create(probePath)) { }
            File.Delete(probePath);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private async Task StopMainAppAsync()
    {
        await StopProcessesByPathAsync(
            "AutoRefreshHDR",
            Path.Combine(_options.InstallDirectory, "AutoRefreshHDR.exe"));
        await StopProcessesByPathAsync(
            "hdr_switch_tray",
            Path.Combine(_options.InstallDirectory, "Utils", "hdr_switch_tray.exe"));
    }

    private static async Task StopProcessesByPathAsync(string processName, string expectedExecutable)
    {
        var expectedPath = Path.GetFullPath(expectedExecutable);
        foreach (var process in Process.GetProcessesByName(processName))
        {
            using (process)
            {
                try
                {
                    var processPath = process.MainModule?.FileName;
                    if (processPath is null || !string.Equals(Path.GetFullPath(processPath), expectedPath, StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (string.Equals(processName, "AutoRefreshHDR", StringComparison.OrdinalIgnoreCase))
                    {
                        var shutdownRequested = false;
                        try
                        {
                            using var shutdownEvent = EventWaitHandle.OpenExisting(UpdateShutdownSignal.GetEventName(process.Id));
                            shutdownEvent.Set();
                            shutdownRequested = true;
                        }
                        catch (WaitHandleCannotBeOpenedException)
                        {
                        }

                        if (shutdownRequested)
                        {
                            try
                            {
                                await process.WaitForExitAsync().WaitAsync(TimeSpan.FromSeconds(10));
                                continue;
                            }
                            catch (TimeoutException)
                            {
                            }
                        }
                    }

                    process.Kill(entireProcessTree: true);
                    await process.WaitForExitAsync();
                }
                catch (ArgumentException)
                {
                }
                catch (InvalidOperationException)
                {
                }
                catch (Win32Exception)
                {
                }
            }
        }
    }

    private Task RestartApplicationsAsync()
    {
        // Start AutoRefreshHDR before ConfigEditor so ConfigEditor sees it running and avoids a duplicate launch.
        if (_options.RestartMainApp)
        {
            var mainAppPath = Path.Combine(_options.InstallDirectory, "AutoRefreshHDR.exe");
            var startInfo = new ProcessStartInfo(mainAppPath)
            {
                WorkingDirectory = _options.InstallDirectory,
                UseShellExecute = true
            };
            startInfo.ArgumentList.Add("--skip-config-editor");

            using var mainProcess = Process.Start(startInfo);
        }

        var editorPath = Path.Combine(_options.InstallDirectory, "ConfigEditor.exe");
        var editorStartInfo = new ProcessStartInfo(editorPath)
        {
            WorkingDirectory = _options.InstallDirectory,
            UseShellExecute = true
        };
        if (!_options.RestartMainApp)
            editorStartInfo.ArgumentList.Add("--skip-main-app-autostart");

        using var editorProcess = Process.Start(editorStartInfo);

        return Task.CompletedTask;
    }

    private async Task RestartApplicationsSafelyAsync()
    {
        try
        {
            await RestartApplicationsAsync();
        }
        catch
        {
        }
    }

    private static async Task WaitForProcessExitAsync(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            await process.WaitForExitAsync();
        }
        catch (ArgumentException)
        {
        }
    }

    private void CloseWindow()
    {
        FormClosing -= PreventClosing;
        Close();
    }

    private void PreventClosing(object? sender, FormClosingEventArgs e) => e.Cancel = true;

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _statusLabel.Dispose();
            _fileLabel.Dispose();
            _progressBar.Dispose();
        }

        base.Dispose(disposing);
    }
}
