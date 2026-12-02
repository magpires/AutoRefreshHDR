using System.IO.Compression;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace UpdateCore;

public sealed record ReleaseUpdate(
    Version Version,
    string TagName,
    string ReleaseName,
    string? ReleaseNotes,
    Uri ReleasePage,
    Uri DownloadUri,
    long Size,
    string Sha256);

public sealed record UpdateCheckResult(Version InstalledVersion, ReleaseUpdate LatestRelease)
{
    public bool IsUpdateAvailable => LatestRelease.Version > InstalledVersion;
}

public readonly record struct DownloadProgress(long BytesReceived, long? TotalBytes);

public sealed record PreparedUpdate(string StagingDirectory, string PackageDirectory);

public readonly record struct InstallProgress(string CurrentFile, long BytesCopied, long TotalBytes)
{
    public int Percentage => TotalBytes <= 0 ? 0 : (int)Math.Clamp(BytesCopied * 100L / TotalBytes, 0, 100);
}

public sealed class GitHubUpdateService
{
    private static readonly Regex VersionTagPattern = new("^v?(\\d+)\\.(\\d+)\\.(\\d+)$", RegexOptions.Compiled | RegexOptions.CultureInvariant);
    private readonly HttpClient _httpClient;
    private readonly Uri _latestReleaseUri;

    public GitHubUpdateService(HttpClient httpClient, Uri? latestReleaseUri = null)
    {
        _httpClient = httpClient;
        _latestReleaseUri = latestReleaseUri ?? new Uri("https://api.github.com/repos/magpires/AutoRefreshHDR/releases/latest");
    }

    public async Task<UpdateCheckResult> CheckForUpdatesAsync(Version installedVersion, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, _latestReleaseUri);
        request.Headers.Accept.ParseAdd("application/vnd.github+json");
        request.Headers.TryAddWithoutValidation("X-GitHub-Api-Version", "2022-11-28");

        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        await using var responseStream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var document = await JsonDocument.ParseAsync(responseStream, cancellationToken: cancellationToken);
        var root = document.RootElement;

        if (GetBoolean(root, "draft") || GetBoolean(root, "prerelease"))
            throw new InvalidDataException("The GitHub release is not a stable published release.");

        var tagName = GetRequiredString(root, "tag_name");
        var version = ParseReleaseVersion(tagName);
        var releaseName = TryGetString(root, "name") ?? tagName;
        var releaseNotes = TryGetString(root, "body");
        var releasePage = GetHttpsUri(root, "html_url");

        var expectedAssetName = $"AutoRefreshHDR-{tagName}.zip";
        var asset = root.GetProperty("assets").EnumerateArray()
            .FirstOrDefault(item => string.Equals(TryGetString(item, "name"), expectedAssetName, StringComparison.Ordinal));

        if (asset.ValueKind == JsonValueKind.Undefined)
            throw new InvalidDataException($"The release does not contain the expected asset '{expectedAssetName}'.");

        var downloadUri = GetHttpsUri(asset, "browser_download_url");
        if (!string.Equals(downloadUri.Host, "github.com", StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException("The update asset must be hosted by github.com.");

        var size = asset.GetProperty("size").GetInt64();
        if (size <= 0)
            throw new InvalidDataException("The update asset has an invalid size.");

        var digest = GetRequiredString(asset, "digest");
        const string sha256Prefix = "sha256:";
        if (!digest.StartsWith(sha256Prefix, StringComparison.OrdinalIgnoreCase) || digest.Length != sha256Prefix.Length + 64)
            throw new InvalidDataException("The release asset does not contain a valid SHA-256 digest.");

        var sha256 = digest[sha256Prefix.Length..];
        if (!sha256.All(Uri.IsHexDigit))
            throw new InvalidDataException("The release asset does not contain a valid SHA-256 digest.");

        return new UpdateCheckResult(NormalizeVersion(installedVersion), new ReleaseUpdate(
            version,
            tagName,
            releaseName,
            releaseNotes,
            releasePage,
            downloadUri,
            size,
            sha256));
    }

    public async Task<PreparedUpdate> DownloadAndPrepareAsync(
        ReleaseUpdate release,
        IProgress<DownloadProgress>? progress,
        IProgress<string>? status,
        CancellationToken cancellationToken = default)
    {
        var stagingRoot = Path.Combine(Path.GetTempPath(), "AutoRefreshHDR", "Updates");
        Directory.CreateDirectory(stagingRoot);
        var stagingDirectory = Path.Combine(stagingRoot, $"{release.Version}-{Guid.NewGuid():N}");
        Directory.CreateDirectory(stagingDirectory);

        try
        {
            var archivePath = Path.Combine(stagingDirectory, "update.zip");
            await DownloadAndVerifyAsync(release, archivePath, progress, cancellationToken);

            status?.Report("Validating update package...");
            var packageDirectory = await Task.Run(
                () => UpdatePackageManager.ExtractAndValidate(archivePath, stagingDirectory, release.Version),
                CancellationToken.None);
            cancellationToken.ThrowIfCancellationRequested();
            return new PreparedUpdate(stagingDirectory, packageDirectory);
        }
        catch
        {
            try
            {
                UpdatePackageManager.TryDeleteStagingDirectory(stagingRoot, stagingDirectory);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
            throw;
        }
    }

    public static Version ParseReleaseVersion(string tagName)
    {
        var match = VersionTagPattern.Match(tagName);
        if (!match.Success)
            throw new InvalidDataException($"Release tag '{tagName}' is not a supported x.y.z version.");

        return new Version(int.Parse(match.Groups[1].Value), int.Parse(match.Groups[2].Value), int.Parse(match.Groups[3].Value));
    }

    public static Version NormalizeVersion(Version version) => new(version.Major, version.Minor, Math.Max(version.Build, 0));

    private async Task DownloadAndVerifyAsync(
        ReleaseUpdate release,
        string destinationPath,
        IProgress<DownloadProgress>? progress,
        CancellationToken cancellationToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, release.DownloadUri);
        using var response = await _httpClient.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var totalBytes = response.Content.Headers.ContentLength ?? release.Size;
        await using var input = await response.Content.ReadAsStreamAsync(cancellationToken);
        await using (var output = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, FileOptions.Asynchronous | FileOptions.SequentialScan))
        {
            var buffer = new byte[81920];
            long bytesReceived = 0;
            int bytesRead;
            while ((bytesRead = await input.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                bytesReceived += bytesRead;
                progress?.Report(new DownloadProgress(bytesReceived, totalBytes));
            }
        }

        cancellationToken.ThrowIfCancellationRequested();
        if (new FileInfo(destinationPath).Length != release.Size)
            throw new InvalidDataException("The downloaded asset size does not match the GitHub release metadata.");

        await using var archive = File.OpenRead(destinationPath);
        var hash = await SHA256.HashDataAsync(archive, cancellationToken);
        var actualDigest = Convert.ToHexString(hash);
        if (!CryptographicOperations.FixedTimeEquals(Convert.FromHexString(actualDigest), Convert.FromHexString(release.Sha256)))
            throw new InvalidDataException("The downloaded release ZIP failed SHA-256 validation.");
    }

    private static string GetRequiredString(JsonElement element, string propertyName) =>
        TryGetString(element, propertyName) ?? throw new InvalidDataException($"The GitHub response is missing '{propertyName}'.");

    private static string? TryGetString(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.String
            ? property.GetString()
            : null;

    private static bool GetBoolean(JsonElement element, string propertyName) =>
        element.TryGetProperty(propertyName, out var property) && property.ValueKind == JsonValueKind.True;

    private static Uri GetHttpsUri(JsonElement element, string propertyName)
    {
        var value = GetRequiredString(element, propertyName);
        if (!Uri.TryCreate(value, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidDataException($"The GitHub response contains an invalid HTTPS URL in '{propertyName}'.");
        return uri;
    }
}

public static class UpdatePackageManager
{
    private static readonly string[] RequiredExecutables = ["ConfigEditor.exe", "AutoRefreshHDR.exe", "AutoRefreshHDR.Updater.exe"];
    private static readonly Regex StagingDirectoryPattern = new("^\\d+\\.\\d+\\.\\d+-[0-9a-f]{32}$", RegexOptions.Compiled | RegexOptions.CultureInvariant | RegexOptions.IgnoreCase);

    public static void CleanupStaleStagingDirectories()
    {
        var stagingRoot = Path.Combine(Path.GetTempPath(), "AutoRefreshHDR", "Updates");
        if (!Directory.Exists(stagingRoot))
            return;

        foreach (var directory in Directory.GetDirectories(stagingRoot))
        {
            if (!StagingDirectoryPattern.IsMatch(Path.GetFileName(directory)))
                continue;

            try
            {
                if (DateTime.UtcNow - Directory.GetLastWriteTimeUtc(directory) > TimeSpan.FromDays(2))
                    TryDeleteStagingDirectory(stagingRoot, directory);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    public static string ExtractAndValidate(string archivePath, string stagingDirectory, Version expectedVersion)
    {
        var extractionDirectory = Path.Combine(stagingDirectory, "Extracted");
        Directory.CreateDirectory(extractionDirectory);

        using (var archive = ZipFile.OpenRead(archivePath))
        {
            if (archive.Entries.Count == 0)
                throw new InvalidDataException("The update ZIP is empty.");
            ValidateArchivePaths(archive, extractionDirectory);
            archive.ExtractToDirectory(extractionDirectory);
        }

        var packageDirectory = FindPackageDirectory(extractionDirectory, expectedVersion);
        foreach (var executable in RequiredExecutables)
        {
            if (!File.Exists(Path.Combine(packageDirectory, executable)))
                throw new InvalidDataException($"The update package is missing '{executable}'.");
        }

        return packageDirectory;
    }

    public static void TryDeleteStagingDirectory(string stagingRoot, string stagingDirectory)
    {
        var root = Path.GetFullPath(stagingRoot).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var target = Path.GetFullPath(stagingDirectory);
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("The staging directory is outside the application update temp directory.");

        if (Directory.Exists(target))
            Directory.Delete(target, recursive: true);
    }

    private static string FindPackageDirectory(string extractionDirectory, Version expectedVersion)
    {
        var topLevelDirectories = Directory.GetDirectories(extractionDirectory);
        var topLevelFiles = Directory.GetFiles(extractionDirectory);
        string packageDirectory;

        if (topLevelFiles.Length == 0 && topLevelDirectories.Length == 1)
        {
            packageDirectory = topLevelDirectories[0];
            var folderName = Path.GetFileName(packageDirectory);
            if (!string.Equals(folderName, expectedVersion.ToString(3), StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The update ZIP root folder does not match its release version.");
        }
        else
        {
            packageDirectory = extractionDirectory;
        }

        return packageDirectory;
    }

    private static void ValidateArchivePaths(ZipArchive archive, string extractionDirectory)
    {
        var root = Path.GetFullPath(extractionDirectory).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
        foreach (var entry in archive.Entries)
        {
            var normalizedEntry = entry.FullName.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            if (Path.IsPathRooted(normalizedEntry))
                throw new InvalidDataException("The update ZIP contains a rooted path.");

            var destination = Path.GetFullPath(Path.Combine(extractionDirectory, normalizedEntry));
            if (!destination.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("The update ZIP contains a path outside its extraction directory.");
        }
    }
}

public static class UpdateInstaller
{
    public static void Apply(string packageDirectory, string installDirectory, IProgress<InstallProgress>? progress = null)
    {
        var packageRoot = Path.GetFullPath(packageDirectory);
        var installRoot = Path.GetFullPath(installDirectory);
        var files = Directory.GetFiles(packageRoot, "*", SearchOption.AllDirectories)
            .Select(path => (Source: path, Relative: Path.GetRelativePath(packageRoot, path)))
            .Where(file => !string.Equals(file.Relative, "appsettings.json", StringComparison.OrdinalIgnoreCase))
            .OrderBy(file => file.Relative, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        if (files.Length == 0)
            throw new InvalidDataException("The update package contains no files to install.");

        var totalBytes = files.Sum(file => new FileInfo(file.Source).Length);
        var bytesCopied = 0L;
        var transactionDirectory = Path.Combine(Path.GetTempPath(), "AutoRefreshHDR", "Rollback", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(transactionDirectory);
        var touchedFiles = new List<(string Destination, string? Backup)>();
        var committed = false;
        var rollbackComplete = false;

        try
        {
            foreach (var file in files)
            {
                var destination = Path.GetFullPath(Path.Combine(installRoot, file.Relative));
                if (!destination.StartsWith(installRoot.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                    throw new InvalidDataException("The update package contains a path outside the installation directory.");

                Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
                string? backupPath = null;
                if (File.Exists(destination))
                {
                    backupPath = Path.Combine(transactionDirectory, file.Relative);
                    Directory.CreateDirectory(Path.GetDirectoryName(backupPath)!);
                    File.Copy(destination, backupPath, overwrite: true);
                }

                touchedFiles.Add((destination, backupPath));
                using var source = new FileStream(file.Source, FileMode.Open, FileAccess.Read, FileShare.Read);
                using var target = new FileStream(destination, FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                int count;
                while ((count = source.Read(buffer, 0, buffer.Length)) > 0)
                {
                    target.Write(buffer, 0, count);
                    bytesCopied += count;
                    progress?.Report(new InstallProgress(file.Relative, bytesCopied, totalBytes));
                }
            }

            committed = true;
        }
        catch (Exception applyError)
        {
            var rollbackErrors = new List<Exception>();
            foreach (var touched in touchedFiles.AsEnumerable().Reverse())
            {
                try
                {
                    if (touched.Backup is null)
                    {
                        if (File.Exists(touched.Destination))
                            File.Delete(touched.Destination);
                    }
                    else
                    {
                        File.Copy(touched.Backup, touched.Destination, overwrite: true);
                    }
                }
                catch (Exception rollbackError)
                {
                    rollbackErrors.Add(rollbackError);
                }
            }

            if (rollbackErrors.Count > 0)
                throw new AggregateException("The update failed and one or more files could not be restored from backup.", [applyError, .. rollbackErrors]);

            rollbackComplete = true;
            throw;
        }
        finally
        {
            if ((committed || rollbackComplete) && Directory.Exists(transactionDirectory))
            {
                try
                {
                    Directory.Delete(transactionDirectory, recursive: true);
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
}
