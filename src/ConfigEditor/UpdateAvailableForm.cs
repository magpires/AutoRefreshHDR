using UpdateCore;

namespace ConfigEditor;

internal sealed class UpdateAvailableForm : Form
{
    public UpdateAvailableForm(Version installedVersion, ReleaseUpdate release)
    {
        Text = "Update available";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(420, 220);

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 4,
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 36),
                new RowStyle(SizeType.Percent, 100),
                new RowStyle(SizeType.Absolute, 12),
                new RowStyle(SizeType.Absolute, 38)
            }
        };

        layout.Controls.Add(new Label
        {
            Text = $"AutoRefreshHDR {release.Version} is available (installed: {installedVersion}).",
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.MiddleLeft
        }, 0, 0);

        var releaseNotes = string.IsNullOrWhiteSpace(release.ReleaseNotes) ? "A new version is available." : release.ReleaseNotes.Trim();
        layout.Controls.Add(new TextBox
        {
            Text = releaseNotes,
            Dock = DockStyle.Fill,
            Multiline = true,
            ReadOnly = true,
            ScrollBars = ScrollBars.Vertical,
            BorderStyle = BorderStyle.FixedSingle
        }, 0, 1);

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false
        };
        var laterButton = new Button { Text = "Remind me later", AutoSize = true, DialogResult = DialogResult.Cancel };
        var updateButton = new Button { Text = "Update now", AutoSize = true, DialogResult = DialogResult.OK };
        buttons.Controls.Add(laterButton);
        buttons.Controls.Add(updateButton);
        layout.Controls.Add(buttons, 0, 3);

        AcceptButton = updateButton;
        CancelButton = laterButton;
        Controls.Add(layout);
    }
}
