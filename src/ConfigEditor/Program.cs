namespace ConfigEditor;

public static class Program
{
    [STAThread]
    private static void Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var startInTray = args.Any(argument => string.Equals(argument, "--tray", StringComparison.OrdinalIgnoreCase));
        Application.Run(new ConfigEditorTrayContext(startInTray));
    }

    internal static string? CurrentConfigPath { get; set; }
}
