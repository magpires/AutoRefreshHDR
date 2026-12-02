namespace AutoRefreshHDR.Updater;

internal sealed record UpdaterOptions(string InstallDirectory, string PackageDirectory, int EditorProcessId, bool RestartMainApp, bool ElevatedRelaunch)
{
    public static UpdaterOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        for (var index = 0; index < args.Length; index++)
        {
            if (args[index] == "--elevated-relaunch")
            {
                values[args[index]] = "true";
                continue;
            }

            if (!args[index].StartsWith("--", StringComparison.Ordinal) || index + 1 >= args.Length)
                throw new ArgumentException($"Invalid updater argument '{args[index]}'.");

            values[args[index]] = args[++index];
        }

        return new UpdaterOptions(
            GetRequired(values, "--install-directory"),
            GetRequired(values, "--package-directory"),
            int.Parse(GetRequired(values, "--editor-process-id")),
            bool.Parse(GetRequired(values, "--restart-main-app")),
            values.ContainsKey("--elevated-relaunch"));
    }

    public string[] ToArguments(bool elevatedRelaunch)
    {
        var arguments = new List<string>
        {
            "--install-directory", InstallDirectory,
            "--package-directory", PackageDirectory,
            "--editor-process-id", EditorProcessId.ToString(),
            "--restart-main-app", RestartMainApp.ToString()
        };

        if (elevatedRelaunch)
            arguments.Add("--elevated-relaunch");

        return arguments.ToArray();
    }

    private static string GetRequired(IReadOnlyDictionary<string, string> values, string key) =>
        values.TryGetValue(key, out var value) ? value : throw new ArgumentException($"Missing updater argument '{key}'.");
}
