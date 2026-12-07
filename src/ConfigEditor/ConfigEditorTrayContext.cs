using ConfigEditor.Services;

namespace ConfigEditor;

internal sealed class ConfigEditorTrayContext : ApplicationContext
{
    private readonly ConfigEditorForm _editor;
    private readonly NotifyIcon _trayIcon;
    private readonly Icon? _trayAppIcon;
    private bool _allowEditorClose;
    private bool _isExiting;

    public ConfigEditorTrayContext(bool startInTray = false, bool skipMainAppAutostart = false)
    {
        _editor = new ConfigEditorForm(startInTray, skipMainAppAutostart);
        _editor.FormClosing += EditorOnFormClosing;

        var menu = new ContextMenuStrip();
        menu.Items.Add("Open ConfigEditor", null, (_, _) => OpenEditor());
        menu.Items.Add("Restart AutoRefreshHDR", null, async (_, _) => await RestartMainAppAsync());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Exit AutoRefreshHDR", null, async (_, _) => await ExitApplicationAsync());

        _trayAppIcon = ConfigEditorForm.LoadAppIcon();
        _trayIcon = new NotifyIcon
        {
            Icon = _trayAppIcon ?? SystemIcons.Application,
            Text = "AutoRefreshHDR",
            ContextMenuStrip = menu,
            Visible = true
        };
        _trayIcon.DoubleClick += (_, _) => OpenEditor();

        if (!startInTray)
            OpenEditor();
        else
            _editor.Show();
    }

    private void OpenEditor()
    {
        if (_isExiting)
            return;

        _editor.Show();
        if (_editor.WindowState == FormWindowState.Minimized)
            _editor.WindowState = FormWindowState.Normal;
        _editor.Activate();
    }

    private void EditorOnFormClosing(object? sender, FormClosingEventArgs e)
    {
        if (_allowEditorClose || e.CloseReason != CloseReason.UserClosing)
            return;

        e.Cancel = true;
        _editor.Hide();
    }

    private async Task RestartMainAppAsync()
    {
        try
        {
            await new ConfigService().RestartMainAppAsync(AppContext.BaseDirectory);
        }
        catch (Exception ex)
        {
            MessageBox.Show(_editor, $"Could not restart AutoRefreshHDR: {ex.Message}",
                "AutoRefreshHDR", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private async Task ExitApplicationAsync()
    {
        if (_isExiting)
            return;

        _isExiting = true;
        try
        {
            await new ConfigService().StopMainAppAsync(AppContext.BaseDirectory);
            _allowEditorClose = true;
            _editor.Close();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _trayAppIcon?.Dispose();
            ExitThread();
        }
        catch (Exception ex)
        {
            _isExiting = false;
            MessageBox.Show(_editor, $"Could not exit AutoRefreshHDR: {ex.Message}",
                "AutoRefreshHDR", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }
}
