using System.ComponentModel;
using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Net.Http.Headers;
using System.Reflection;
using Shared.Models;
using Shared.Services;
using ConfigEditor.Services;
using UpdateCore;

namespace ConfigEditor;

public class ConfigEditorForm : Form
{
    private const string ProgramNameColumnName = "ProgramNameDGV";

    private readonly CheckBox _chkUseAutoRefreshRate;
    private readonly CheckBox _chkUseAutoHdr;
    private readonly CheckBox _chkUseBrightness;

    private readonly DataGridView _grid;
    private readonly Button _saveButton;
    private readonly Button _addRowButton;
    private readonly Button _addFileRowButton;
    private readonly Button _removeRowButton;
    
    private readonly ConfigService _configService;
    private readonly HttpClient _updateHttpClient;
    private readonly GitHubUpdateService _updateService;
    private readonly Icon? _appIcon;
    private readonly bool _startInTray;
    private readonly bool _skipMainAppAutostart;
    private string? _configPath;
    private DisplayConfig _currentConfig = new();
    private BindingList<ProgramDisplayConfig> _bindingList = new();
    private bool _hasUnsavedChanges;
    private bool _updateWorkflowRunning;

    public ConfigEditorForm(bool startInTray = false, bool skipMainAppAutostart = false)
    {
        _startInTray = startInTray;
        _skipMainAppAutostart = skipMainAppAutostart;
        _configService = new ConfigService();
        _updateHttpClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
        var editorVersion = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "0.0.0";
        _updateHttpClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("AutoRefreshHDR-ConfigEditor", editorVersion));
        _updateService = new GitHubUpdateService(_updateHttpClient);
        
        Text = "AutoRefreshHDR - Config Editor";
        Width = 900;
        Height = 650;
        StartPosition = FormStartPosition.CenterScreen;
        _appIcon = LoadAppIcon();
        if (_appIcon is not null)
            Icon = _appIcon;

        var menuStrip = new MenuStrip
        {
            Dock = DockStyle.Fill,
            GripStyle = ToolStripGripStyle.Hidden,
            BackColor = Color.White,
            Renderer = new WhiteMenuStripRenderer()
        };
        var helpMenuItem = new ToolStripMenuItem("Help");
        var aboutMenuItem = new ToolStripMenuItem("About...");
        aboutMenuItem.Click += (_, _) => ShowAbout();
        helpMenuItem.DropDownItems.Add(aboutMenuItem);
        menuStrip.Items.Add(helpMenuItem);
        
        var mainLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(8),
            ColumnCount = 1,
            RowCount = 3,
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 70), 
                new RowStyle(SizeType.Percent, 100),
                new RowStyle(SizeType.Absolute, 50)
            }
        };

        var globalSettingsGroup = new GroupBox
        {
            Text = "Global Settings",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };
        
        var globalSettingsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
            WrapContents = false
        };

        _chkUseAutoRefreshRate = new CheckBox { Text = "Use Auto Refresh Rate", AutoSize = true, Padding = new Padding(0,0,20,0)};
        _chkUseAutoHdr = new CheckBox { Text = "Use Auto HDR", AutoSize = true, Padding = new Padding(0,0,20,0) };
        _chkUseBrightness = new CheckBox { Text = "Use Brightness Level", AutoSize = true };
        _chkUseAutoRefreshRate.CheckedChanged += (_, _) => _hasUnsavedChanges = true;
        _chkUseAutoHdr.CheckedChanged += (_, _) => _hasUnsavedChanges = true;
        _chkUseBrightness.CheckedChanged += (_, _) => _hasUnsavedChanges = true;

        globalSettingsPanel.Controls.Add(_chkUseAutoRefreshRate);
        globalSettingsPanel.Controls.Add(_chkUseAutoHdr);
        globalSettingsPanel.Controls.Add(_chkUseBrightness);
        globalSettingsGroup.Controls.Add(globalSettingsPanel);

        var programSettingsGroup = new GroupBox
        {
            Text = "Per-Program Settings",
            Dock = DockStyle.Fill,
            Padding = new Padding(10)
        };
        
        var programSettingsLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 2,
            RowStyles = { new RowStyle(SizeType.Absolute, 40), new RowStyle(SizeType.Percent, 100) }
        };
        
        _addRowButton = new Button { Text = "+ Add", Width = 70 };
        _addRowButton.Click += (_, _) => AddRow();

        _addFileRowButton = new Button { Text = "+ Add File...", Width = 95 };
        _addFileRowButton.Click += (_, _) => AddRowByFile();

        _removeRowButton = new Button { Text = "- Remove", Width = 80 };
        _removeRowButton.Click += (_, _) => RemoveSelectedRow();
        
        var gridButtonsPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.LeftToRight,
        };
        gridButtonsPanel.Controls.Add(_addRowButton);
        gridButtonsPanel.Controls.Add(_addFileRowButton);
        gridButtonsPanel.Controls.Add(_removeRowButton);
        
        _grid = new DataGridView
        {
            Dock = DockStyle.Fill,
            AutoGenerateColumns = false,
            AllowUserToAddRows = false,
            AllowUserToDeleteRows = false,
            SelectionMode = DataGridViewSelectionMode.FullRowSelect,
            MultiSelect = false,
            AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill,
            BackgroundColor = Color.White,
            RowHeadersVisible = false
        };

        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(ProgramDisplayConfig.Active), HeaderText = "Active", Width = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { Name = ProgramNameColumnName, DataPropertyName = nameof(ProgramDisplayConfig.ProgramName), HeaderText = "Program Name", Width = 300 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProgramDisplayConfig.RefreshRate), HeaderText = "Refresh (Hz)", Width = 90 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(ProgramDisplayConfig.Hdr), HeaderText = "HDR", Width = 60 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { DataPropertyName = nameof(ProgramDisplayConfig.BrightnessLevel), HeaderText = "Brightness (0-100)", Width = 110 });
        _grid.Columns.Add(new DataGridViewCheckBoxColumn { DataPropertyName = nameof(ProgramDisplayConfig.OnlyWhenFullscreen), HeaderText = "Only Fullscreen", Width = 110 });
        _grid.EditingControlShowing += GridOnEditingControlShowing;
        _grid.CellEndEdit += GridOnCellEndEdit;
        _grid.CurrentCellDirtyStateChanged += GridOnCurrentCellDirtyStateChanged;
        _grid.CellValueChanged += GridOnCellValueChanged;
        _grid.DataBindingComplete += GridOnDataBindingComplete;
        
        programSettingsLayout.Controls.Add(gridButtonsPanel, 0, 0);
        programSettingsLayout.Controls.Add(_grid, 0, 1);
        programSettingsGroup.Controls.Add(programSettingsLayout);
        
        _saveButton = new Button { Text = "Save && Restart", Width = 130, Enabled = false };
        _saveButton.Click += SaveButtonOnClick;

        var bottomPanel = new Panel
        {
            Dock = DockStyle.Fill
        };

        bottomPanel.Controls.Add(_saveButton);
        _saveButton.Dock = DockStyle.Right;
        
        mainLayout.Controls.Add(globalSettingsGroup, 0, 0);
        mainLayout.Controls.Add(programSettingsGroup, 0, 1);
        mainLayout.Controls.Add(bottomPanel, 0, 2);

        var windowLayout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 1,
            RowCount = 3,
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 25),
                new RowStyle(SizeType.Absolute, 1),
                new RowStyle(SizeType.Percent, 100)
            }
        };
        var menuSeparator = new Panel { Dock = DockStyle.Fill, BackColor = SystemColors.ControlDark };
        windowLayout.Controls.Add(menuStrip, 0, 0);
        windowLayout.Controls.Add(menuSeparator, 0, 1);
        windowLayout.Controls.Add(mainLayout, 0, 2);

        MainMenuStrip = menuStrip;
        Controls.Add(windowLayout);

        Load += (_, _) => TryLoadDefaultConfig();
        Shown += async (_, _) =>
        {
            if (_startInTray)
                Hide();

            if (!_skipMainAppAutostart)
                EnsureMainAppRunningOnStartup();
            UpdatePackageManager.CleanupStaleStagingDirectories();
            await CheckForUpdatesAsync(manual: false);
        };
        FormClosed += (_, _) =>
        {
            _updateHttpClient.Dispose();
            _appIcon?.Dispose();
        };
    }

    internal static Icon? LoadAppIcon()
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ConfigEditor.AutoRefreshHDR.ico");
        return stream is null ? null : new Icon(stream);
    }

    internal static Bitmap? LoadAppIconBitmap(int size)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ConfigEditor.AutoRefreshHDR.ico");
        if (stream is null)
            return null;

        using var sizedIcon = new Icon(stream, new Size(size, size));
        return sizedIcon.ToBitmap();
    }

    [AllowNull] public sealed override string Text
    {
        get => base.Text;
        set => base.Text = value;
    }

    private void TryLoadDefaultConfig()
    {
        var baseDir = AppContext.BaseDirectory;
        var localPath = Path.Combine(baseDir, "appsettings.json");

        if (!File.Exists(localPath))
        {
            _configService.CreateEmptyConfig(localPath);
        }
        
        LoadConfigFile(localPath);
    }

    private void EnsureMainAppRunningOnStartup()
    {
        try
        {
            var baseDir = Path.GetDirectoryName(_configPath) ?? AppContext.BaseDirectory;
            _configService.EnsureMainAppRunning(baseDir);
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                this,
                $"Could not start AutoRefreshHDR: {ex.Message}",
                "AutoRefreshHDR Startup",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
        }
    }

    private async void ShowAbout()
    {
        using var aboutForm = new AboutForm();
        if (aboutForm.ShowDialog(this) == DialogResult.Retry)
            await CheckForUpdatesAsync(manual: true);
    }

    private async Task CheckForUpdatesAsync(bool manual)
    {
        if (IsDevelopmentBuild)
        {
            if (manual)
                MessageBox.Show(this, "Update installation is disabled in development builds.", "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        if (_updateWorkflowRunning)
        {
            if (manual)
                MessageBox.Show(this, "An update check is already in progress.", "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }

        _updateWorkflowRunning = true;
        var updateAccepted = false;
        PreparedUpdate? downloadedUpdate = null;
        try
        {
            UpdateCheckResult result;
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(20)))
                result = await _updateService.CheckForUpdatesAsync(GetInstalledVersion(), timeout.Token);

            if (!result.IsUpdateAvailable)
            {
                if (manual)
                    MessageBox.Show(this, $"No newer update is available. Installed version: {result.InstalledVersion}; latest stable release: {result.LatestRelease.Version}.", "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (var updateDialog = new UpdateAvailableForm(result.InstalledVersion, result.LatestRelease))
            {
                if (updateDialog.ShowDialog(this) != DialogResult.OK)
                    return;
                updateAccepted = true;
            }

            using var downloadTimeout = new CancellationTokenSource(TimeSpan.FromMinutes(30));
            using var downloadDialog = new UpdateDownloadForm(
                (downloadProgress, statusProgress, cancellationToken) => _updateService.DownloadAndPrepareAsync(
                    result.LatestRelease,
                    downloadProgress,
                    statusProgress,
                    cancellationToken),
                downloadTimeout.Token);

            if (downloadDialog.ShowDialog(this) != DialogResult.OK || downloadDialog.PreparedUpdate is null)
            {
                if (downloadDialog.Error is not null)
                    MessageBox.Show(this, $"The update could not be downloaded or prepared: {downloadDialog.Error.Message}", "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
                return;
            }

            downloadedUpdate = downloadDialog.PreparedUpdate;
            _grid.EndEdit();
            if (BindingContext?[_bindingList] is CurrencyManager currencyManager)
                currencyManager.EndCurrentEdit();

            if (_hasUnsavedChanges && MessageBox.Show(
                    this,
                    "The ConfigEditor must close to install the update. Any unsaved changes will be lost. Continue?",
                    "Unsaved changes",
                    MessageBoxButtons.YesNo,
                    MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            StartUpdater(downloadedUpdate);
            downloadedUpdate = null;
        }
        catch (OperationCanceledException) when (!manual)
        {
        }
        catch (Exception ex)
        {
            if (manual || updateAccepted)
                MessageBox.Show(this, $"Unable to check for updates: {ex.Message}", "Check for updates", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            _updateWorkflowRunning = false;
            if (downloadedUpdate is not null)
            {
                try
                {
                    UpdatePackageManager.TryDeleteStagingDirectory(
                        Path.Combine(Path.GetTempPath(), "AutoRefreshHDR", "Updates"),
                        downloadedUpdate.StagingDirectory);
                }
                catch (IOException)
                {
                }
                catch (UnauthorizedAccessException)
                {
                }
            }
        }
    }

    private void StartUpdater(PreparedUpdate preparedUpdate)
    {
        var updaterPath = Path.Combine(preparedUpdate.PackageDirectory, "AutoRefreshHDR.Updater.exe");
        var startInfo = new ProcessStartInfo
        {
            FileName = updaterPath,
            WorkingDirectory = preparedUpdate.PackageDirectory,
            UseShellExecute = false
        };
        startInfo.ArgumentList.Add("--install-directory");
        startInfo.ArgumentList.Add(AppContext.BaseDirectory);
        startInfo.ArgumentList.Add("--package-directory");
        startInfo.ArgumentList.Add(preparedUpdate.PackageDirectory);
        startInfo.ArgumentList.Add("--editor-process-id");
        startInfo.ArgumentList.Add(Environment.ProcessId.ToString());
        startInfo.ArgumentList.Add("--restart-main-app");
        startInfo.ArgumentList.Add(IsMainAppRunningFromInstallDirectory().ToString());

        if (Process.Start(startInfo) is null)
            throw new InvalidOperationException("The update helper could not be started.");

        Close();
    }

    private static Version GetInstalledVersion()
    {
        var version = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
        return GitHubUpdateService.NormalizeVersion(version);
    }

    private static bool IsDevelopmentBuild
    {
        get
        {
#if DEBUG
            return true;
#else
            var applicationDirectory = Path.GetFullPath(AppContext.BaseDirectory);
            return applicationDirectory.Contains(
                $"{Path.DirectorySeparatorChar}bin{Path.DirectorySeparatorChar}",
                StringComparison.OrdinalIgnoreCase);
#endif
        }
    }

    private static bool IsMainAppRunningFromInstallDirectory()
    {
        var expectedPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "AutoRefreshHDR.exe"));
        foreach (var process in Process.GetProcessesByName("AutoRefreshHDR"))
        {
            using (process)
            {
                try
                {
                    if (string.Equals(Path.GetFullPath(process.MainModule?.FileName ?? string.Empty), expectedPath, StringComparison.OrdinalIgnoreCase))
                        return true;
                }
                catch (Exception ex) when (ex is ArgumentException or InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
                {
                }
            }
        }

        return false;
    }

    internal sealed class AboutForm : Form
    {
        private readonly Bitmap? _logoBitmap;
        private readonly Font _titleFont;

        public AboutForm()
        {
            var version = Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "Unknown";

            Text = "About AutoRefreshHDR";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            ClientSize = new Size(380, 184);

            _logoBitmap = LoadAppIconBitmap(128);
            _titleFont = new Font(SystemFonts.DefaultFont.FontFamily, 11.5f, FontStyle.Bold);

            var layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(20, 18, 20, 16),
                ColumnCount = 1,
                RowCount = 3,
                RowStyles =
                {
                    new RowStyle(SizeType.Percent, 100),
                    new RowStyle(SizeType.Absolute, 14),
                    new RowStyle(SizeType.Absolute, 32)
                }
            };

            var contentPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = 2,
                RowCount = 1,
                ColumnStyles =
                {
                    new ColumnStyle(SizeType.Absolute, 84),
                    new ColumnStyle(SizeType.Percent, 100)
                }
            };

            var iconBox = new PictureBox
            {
                Image = _logoBitmap,
                Size = new Size(68, 68),
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(0, 2, 16, 0),
                Anchor = AnchorStyles.Top | AnchorStyles.Left
            };

            var infoPanel = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Margin = Padding.Empty,
                ColumnCount = 1,
                RowCount = 4,
                RowStyles =
                {
                    new RowStyle(SizeType.AutoSize),
                    new RowStyle(SizeType.AutoSize),
                    new RowStyle(SizeType.AutoSize),
                    new RowStyle(SizeType.Percent, 100)
                }
            };

            infoPanel.Controls.Add(new Label
            {
                Text = "AutoRefreshHDR",
                Font = _titleFont,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 6)
            }, 0, 0);
            infoPanel.Controls.Add(new Label
            {
                Text = $"Version {version}",
                AutoSize = true,
                Margin = new Padding(0, 0, 0, 4)
            }, 0, 1);
            infoPanel.Controls.Add(new Label
            {
                Text = "Developer: magpires",
                AutoSize = true,
                ForeColor = SystemColors.GrayText,
                Margin = Padding.Empty
            }, 0, 2);

            contentPanel.Controls.Add(iconBox, 0, 0);
            contentPanel.Controls.Add(infoPanel, 1, 0);
            layout.Controls.Add(contentPanel, 0, 0);

            var divider = new Panel
            {
                Height = 1,
                Dock = DockStyle.Top,
                Margin = new Padding(0, 6, 0, 6),
                BackColor = Color.FromArgb(220, 224, 230)
            };
            layout.Controls.Add(divider, 0, 1);

            var checkUpdatesButton = new Button
            {
                Text = "Check for updates",
                AutoSize = true,
                Padding = new Padding(8, 2, 8, 2),
                Anchor = AnchorStyles.Right | AnchorStyles.Bottom
            };
            checkUpdatesButton.Click += (_, _) => DialogResult = DialogResult.Retry;
            layout.Controls.Add(checkUpdatesButton, 0, 2);

            Controls.Add(layout);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _logoBitmap?.Dispose();
                _titleFont.Dispose();
            }

            base.Dispose(disposing);
        }
    }

    private sealed class WhiteMenuStripRenderer : ToolStripSystemRenderer
    {
        protected override void OnRenderToolStripBackground(ToolStripRenderEventArgs e)
        {
            e.Graphics.FillRectangle(Brushes.White, e.AffectedBounds);
        }
    }

    private void LoadConfigFile(string path)
    {
        try
        {
            _configPath = path;
            Program.CurrentConfigPath = path;

            Text = "AutoRefreshHDR - Config Editor";
            
            _currentConfig = _configService.LoadConfig(path);

            _chkUseAutoRefreshRate.Checked = _currentConfig.UseAutoRefreshRate;
            _chkUseAutoHdr.Checked = _currentConfig.UseAutoHdr;
            _chkUseBrightness.Checked = _currentConfig.UseBrightnessLevel;

            _bindingList = new BindingList<ProgramDisplayConfig>(_currentConfig.ProgramDisplayConfigs);
            _grid.DataSource = _bindingList;

            _saveButton.Enabled = true;
            _hasUnsavedChanges = false;
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error reading appsettings.json: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private void GridOnEditingControlShowing(object? sender, DataGridViewEditingControlShowingEventArgs e)
    {
        e.Control.KeyPress -= NumericOnlyKeyPress;

        if (_grid.CurrentCell is not { } currentCell)
            return;

        var columnName = _grid.Columns[currentCell.ColumnIndex].DataPropertyName;

        if (columnName is nameof(ProgramDisplayConfig.RefreshRate) or nameof(ProgramDisplayConfig.BrightnessLevel))
        {
            e.Control.KeyPress += NumericOnlyKeyPress;
        }
    }
    
    private void NumericOnlyKeyPress(object? sender, KeyPressEventArgs e)
    {
        if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar))
        {
            e.Handled = true;
        }
    }

    private void GridOnCellEndEdit(object? sender, DataGridViewCellEventArgs e)
    {
        var column = _grid.Columns[e.ColumnIndex];
        var columnName = column.DataPropertyName;

        if (columnName == nameof(ProgramDisplayConfig.BrightnessLevel))
        {
            var cell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
            var cellValue = cell.Value?.ToString();

            if (uint.TryParse(cellValue, out var value) && value > 0x64)
            {
                MessageBox.Show("The Brightness value cannot be greater than 100. It will be adjusted to 100.", "Invalid Value", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                cell.Value = (uint)100;
            }
        }
    }

    private void GridOnCurrentCellDirtyStateChanged(object? sender, EventArgs e)
    {
        if (_grid.IsCurrentCellDirty && _grid.CurrentCell is DataGridViewCheckBoxCell)
            _grid.CommitEdit(DataGridViewDataErrorContexts.Commit);
    }

    private void GridOnCellValueChanged(object? sender, DataGridViewCellEventArgs e)
    {
        if (e.RowIndex < 0) return;
        _hasUnsavedChanges = true;

        var changedColumn = _grid.Columns[e.ColumnIndex];
        if (changedColumn.DataPropertyName != nameof(ProgramDisplayConfig.Hdr)) return;

        var isHdrEnabled = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex].Value is true;
        ApplyFullscreenLock(e.RowIndex, isHdrEnabled);
    }

    private void GridOnDataBindingComplete(object? sender, DataGridViewBindingCompleteEventArgs e)
    {
        var hdrColIndex = _grid.Columns
            .Cast<DataGridViewColumn>()
            .FirstOrDefault(c => c.DataPropertyName == nameof(ProgramDisplayConfig.Hdr))?.Index;

        if (hdrColIndex is null) return;

        foreach (DataGridViewRow row in _grid.Rows)
        {
            var isHdrEnabled = row.Cells[hdrColIndex.Value].Value is true;
            ApplyFullscreenLock(row.Index, isHdrEnabled);
        }
    }

    private void ApplyFullscreenLock(int rowIndex, bool isHdrEnabled)
    {
        var fullscreenCol = _grid.Columns
            .Cast<DataGridViewColumn>()
            .FirstOrDefault(c => c.DataPropertyName == nameof(ProgramDisplayConfig.OnlyWhenFullscreen));

        if (fullscreenCol is null) return;

        var fullscreenCell = _grid.Rows[rowIndex].Cells[fullscreenCol.Index];

        if (isHdrEnabled)
        {
            fullscreenCell.Value = false;
            fullscreenCell.ReadOnly = true;
            fullscreenCell.Style.BackColor = SystemColors.Control;
            fullscreenCell.Style.ForeColor = SystemColors.GrayText;
            fullscreenCell.ToolTipText =
                "Only Fullscreen is not available when HDR is enabled. This option only works in SDR mode.";
        }
        else
        {
            fullscreenCell.ReadOnly = false;
            fullscreenCell.Style.BackColor = Color.White;
            fullscreenCell.Style.ForeColor = SystemColors.ControlText;
            fullscreenCell.ToolTipText = string.Empty;
        }
    }

    private static (uint RefreshRate, uint Brightness) GetDefaultDisplaySettings()
    {
        var refreshRate = DisplaySettingsManagerService.TryGetCurrentRefreshRate(out var currentRefresh) && currentRefresh > 0
            ? currentRefresh
            : 60;

        var brightness = DisplaySettingsManagerService.TryGetCurrentBrightness(out var currentBrightness)
            ? currentBrightness
            : 50;

        return (refreshRate, brightness);
    }

    private void AddRow()
    {
        var (defaultRefresh, defaultBrightness) = GetDefaultDisplaySettings();

        var newConfig = new ProgramDisplayConfig
        {
            ProgramName = string.Empty,
            RefreshRate = defaultRefresh,
            Hdr = false,
            BrightnessLevel = defaultBrightness,
            Active = true,
            OnlyWhenFullscreen = false
        };
        _bindingList.Add(newConfig);
        _hasUnsavedChanges = true;

        var newIndex = _bindingList.IndexOf(newConfig);
        if (newIndex >= 0 && newIndex < _grid.Rows.Count)
        {
            _grid.ClearSelection();
            _grid.Rows[newIndex].Selected = true;
            var programNameCol = _grid.Columns[ProgramNameColumnName];
            if (programNameCol != null)
            {
                _grid.CurrentCell = _grid.Rows[newIndex].Cells[programNameCol.Index];
            }
        }
    }

    private void AddRowByFile()
    {
        using var ofd = new OpenFileDialog();
        ofd.Title = "Select the executable.";
        ofd.Filter = "Executables (*.exe)|*.exe|All files (*.*)|*.*";
        ofd.CheckFileExists = true;

        if (ofd.ShowDialog(this) == DialogResult.OK)
        {
            var fileName = Path.GetFileName(ofd.FileName);
            if (_bindingList.Any(p => p.ProgramName.Equals(fileName, StringComparison.OrdinalIgnoreCase)))
            {
                MessageBox.Show($"The program '{fileName}' already exists in the list.", "Duplicate Program", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            var (defaultRefresh, defaultBrightness) = GetDefaultDisplaySettings();
            
            _bindingList.Add(new ProgramDisplayConfig
            {
                ProgramName = fileName,
                RefreshRate = defaultRefresh,
                Hdr = false,
                BrightnessLevel = defaultBrightness,
                Active = true,
                OnlyWhenFullscreen = false
            });
            _hasUnsavedChanges = true;
        }
    }

    private void RemoveSelectedRow()
    {
        if (_grid.CurrentRow == null || _grid.CurrentRow.Index < 0) return;
        var item = _grid.CurrentRow.DataBoundItem as ProgramDisplayConfig;
        if (item != null)
        {
            _bindingList.Remove(item);
            _hasUnsavedChanges = true;
        }
    }

    private async void SaveButtonOnClick(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(_configPath) || !File.Exists(_configPath))
        {
            MessageBox.Show("No valid appsettings.json file selected.", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        _grid.EndEdit();
        if (BindingContext?[_bindingList] is CurrencyManager cm)
        {
            cm.EndCurrentEdit();
        }

        var invalidProfileIndex = -1;
        for (var index = 0; index < _bindingList.Count; index++)
        {
            if (!_bindingList[index].Active || !string.IsNullOrWhiteSpace(_bindingList[index].ProgramName))
                continue;

            invalidProfileIndex = index;
            break;
        }

        if (invalidProfileIndex >= 0)
        {
            var programNameColumn = _grid.Columns[ProgramNameColumnName];
            if (programNameColumn is not null)
                _grid.CurrentCell = _grid.Rows[invalidProfileIndex].Cells[programNameColumn.Index];
            MessageBox.Show("Enter a Program Name for every active profile before saving.", "Program Name Required",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _currentConfig.UseAutoRefreshRate = _chkUseAutoRefreshRate.Checked;
        _currentConfig.UseAutoHdr = _chkUseAutoHdr.Checked;
        _currentConfig.UseBrightnessLevel = _chkUseBrightness.Checked;
        _currentConfig.ProgramDisplayConfigs = _bindingList.ToList();

        try
        {
            _configService.SaveConfig(_configPath, _currentConfig);
            _hasUnsavedChanges = false;
            _saveButton.Enabled = false;
            await _configService.RestartMainAppAsync(
                Path.GetDirectoryName(_configPath) ?? AppContext.BaseDirectory);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Error saving or restarting: {ex.Message}", "Error",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            _saveButton.Enabled = true;
        }

        MessageBox.Show("Settings saved and AutoRefreshHDR restarted.", "Sucess",
            MessageBoxButtons.OK, MessageBoxIcon.Information);
    }
}
