namespace AutoRefreshHDR.Updater;

internal static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        try
        {
            Application.Run(new UpdateForm(UpdaterOptions.Parse(args)));
        }
        catch (Exception ex)
        {
            MessageBox.Show($"The updater could not start: {ex.Message}", "Update failed", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Environment.ExitCode = 1;
        }
    }
}
