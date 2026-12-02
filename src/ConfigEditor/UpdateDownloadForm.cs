using UpdateCore;

namespace ConfigEditor;

internal sealed class UpdateDownloadForm : Form
{
    private readonly Func<IProgress<DownloadProgress>, IProgress<string>, CancellationToken, Task<PreparedUpdate>> _download;
    private readonly CancellationToken _timeoutToken;
    private readonly CancellationTokenSource _cancellation = new();
    private readonly Label _statusLabel;
    private readonly ProgressBar _progressBar;
    private readonly Button _cancelButton;
    private bool _isPreparing;

    public PreparedUpdate? PreparedUpdate { get; private set; }
    public Exception? Error { get; private set; }

    public UpdateDownloadForm(
        Func<IProgress<DownloadProgress>, IProgress<string>, CancellationToken, Task<PreparedUpdate>> download,
        CancellationToken timeoutToken)
    {
        _download = download;
        _timeoutToken = timeoutToken;

        Text = "Downloading update";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        ClientSize = new Size(430, 130);

        _statusLabel = new Label { Text = "Downloading update...", Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft };
        _progressBar = new ProgressBar { Dock = DockStyle.Fill, Minimum = 0, Maximum = 100, Style = ProgressBarStyle.Continuous };
        _cancelButton = new Button { Text = "Cancel", AutoSize = true, Anchor = AnchorStyles.Right };
        _cancelButton.Click += (_, _) => _cancellation.Cancel();

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            Padding = new Padding(16),
            ColumnCount = 1,
            RowCount = 3,
            RowStyles =
            {
                new RowStyle(SizeType.Absolute, 26),
                new RowStyle(SizeType.Absolute, 22),
                new RowStyle(SizeType.Percent, 100)
            }
        };
        layout.Controls.Add(_statusLabel, 0, 0);
        layout.Controls.Add(_progressBar, 0, 1);
        layout.Controls.Add(_cancelButton, 0, 2);
        Controls.Add(layout);

        Shown += async (_, _) => await DownloadAsync();
        FormClosing += (_, e) =>
        {
            if (DialogResult == DialogResult.None)
            {
                e.Cancel = true;
                if (!_isPreparing)
                    _cancellation.Cancel();
            }
        };
    }

    private async Task DownloadAsync()
    {
        using var linkedCancellation = CancellationTokenSource.CreateLinkedTokenSource(_timeoutToken, _cancellation.Token);
        var downloadProgress = new Progress<DownloadProgress>(progress =>
        {
            if (progress.TotalBytes is > 0)
            {
                _progressBar.Style = ProgressBarStyle.Continuous;
                _progressBar.Value = (int)Math.Clamp(progress.BytesReceived * 100L / progress.TotalBytes.Value, 0, 100);
            }
            else
            {
                _progressBar.Style = ProgressBarStyle.Marquee;
            }
        });
        var statusProgress = new Progress<string>(status =>
        {
            _statusLabel.Text = status;
            if (status.Contains("validat", StringComparison.OrdinalIgnoreCase))
            {
                _isPreparing = true;
                _progressBar.Style = ProgressBarStyle.Marquee;
                _cancelButton.Enabled = false;
            }
        });

        try
        {
            PreparedUpdate = await _download(downloadProgress, statusProgress, linkedCancellation.Token);
            DialogResult = DialogResult.OK;
        }
        catch (OperationCanceledException)
        {
            if (_cancellation.IsCancellationRequested)
                DialogResult = DialogResult.Cancel;
            else
            {
                Error = new TimeoutException("The update download timed out.");
                DialogResult = DialogResult.Abort;
            }
        }
        catch (Exception ex)
        {
            Error = ex;
            DialogResult = DialogResult.Abort;
        }

        Close();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            _cancellation.Dispose();

        base.Dispose(disposing);
    }
}
