using System.IO.Compression;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using UpdateCore;

namespace AutoRefreshHDR.UpdateCore.Tests;

public sealed class UpdateServiceTests
{
    [Theory]
    [InlineData("v2.3.4", 2, 3, 4)]
    [InlineData("2.3.4", 2, 3, 4)]
    public void ParseReleaseVersion_AcceptsThreePartVersions(string tag, int major, int minor, int build)
    {
        Assert.Equal(new Version(major, minor, build), GitHubUpdateService.ParseReleaseVersion(tag));
    }

    [Theory]
    [InlineData("v2.3")]
    [InlineData("release-2.3.4")]
    [InlineData("v2.3.4-beta.1")]
    public void ParseReleaseVersion_RejectsUnsupportedTags(string tag)
    {
        Assert.Throws<InvalidDataException>(() => GitHubUpdateService.ParseReleaseVersion(tag));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_IdentifiesNewReleaseAndReadsAssetDigest()
    {
        var service = CreateService(CreateReleaseResponse("v2.1.0"));

        var result = await service.CheckForUpdatesAsync(new Version(2, 0, 0, 0));

        Assert.True(result.IsUpdateAvailable);
        Assert.Equal(new Version(2, 1, 0), result.LatestRelease.Version);
        Assert.Equal("a", result.LatestRelease.ReleaseNotes);
        Assert.Equal(64, result.LatestRelease.Sha256.Length);
    }

    [Fact]
    public async Task CheckForUpdatesAsync_NormalizesAssemblyRevisionAndRecognizesCurrentRelease()
    {
        var service = CreateService(CreateReleaseResponse("v2.0.0"));

        var result = await service.CheckForUpdatesAsync(new Version(2, 0, 0, 0));

        Assert.False(result.IsUpdateAvailable);
        Assert.Equal(new Version(2, 0, 0), result.InstalledVersion);
    }

    [Fact]
    public async Task CheckForUpdatesAsync_RejectsMissingAsset()
    {
        var json = CreateReleaseJson("v2.1.0", assetName: "wrong-name.zip");
        var service = CreateService(json);

        await Assert.ThrowsAsync<InvalidDataException>(() => service.CheckForUpdatesAsync(new Version(2, 0, 0)));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_ReportsGitHubErrors()
    {
        var service = new GitHubUpdateService(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.ServiceUnavailable))));

        await Assert.ThrowsAsync<HttpRequestException>(() => service.CheckForUpdatesAsync(new Version(2, 0, 0)));
    }

    [Fact]
    public async Task CheckForUpdatesAsync_ObservesCancellationDuringNetworkWait()
    {
        var handler = new StubHandler(async (_, token) =>
        {
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return new HttpResponseMessage(HttpStatusCode.OK);
        });
        var service = new GitHubUpdateService(new HttpClient(handler));
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(50));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => service.CheckForUpdatesAsync(new Version(2, 0, 0), cancellation.Token));
    }

    [Fact]
    public async Task DownloadAndPrepareAsync_ExtractsVersionedPackage()
    {
        var archive = CreatePackageArchive("2.1.0");
        var release = CreateRelease(archive, new Version(2, 1, 0));
        var service = new GitHubUpdateService(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(archive)
        })));

        var prepared = await service.DownloadAndPrepareAsync(release, null, null);

        try
        {
            Assert.True(File.Exists(Path.Combine(prepared.PackageDirectory, "ConfigEditor.exe")));
            Assert.True(File.Exists(Path.Combine(prepared.PackageDirectory, "AutoRefreshHDR.Updater.exe")));
        }
        finally
        {
            UpdatePackageManager.TryDeleteStagingDirectory(Path.GetDirectoryName(prepared.StagingDirectory)!, prepared.StagingDirectory);
        }
    }

    [Fact]
    public async Task DownloadAndPrepareAsync_RejectsInvalidSha256()
    {
        var archive = CreatePackageArchive("2.1.0");
        var valid = CreateRelease(archive, new Version(2, 1, 0));
        var release = valid with { Sha256 = new string('0', 64) };
        var service = new GitHubUpdateService(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(archive)
        })));

        await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadAndPrepareAsync(release, null, null));
    }

    [Fact]
    public async Task DownloadAndPrepareAsync_RejectsInvalidZipEvenWhenDigestMatches()
    {
        byte[] invalidArchive = [1, 2, 3, 4, 5];
        var release = CreateRelease(invalidArchive, new Version(2, 1, 0));
        var service = new GitHubUpdateService(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new ByteArrayContent(invalidArchive)
        })));

        await Assert.ThrowsAsync<InvalidDataException>(() => service.DownloadAndPrepareAsync(release, null, null));
    }

    [Fact]
    public void ExtractAndValidate_RejectsZipSlipEntries()
    {
        var root = CreateTempDirectory();
        var archivePath = Path.Combine(root, "unsafe.zip");
        using (var archive = ZipFile.Open(archivePath, ZipArchiveMode.Create))
        {
            var entry = archive.CreateEntry("../escape.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("unsafe");
        }

        try
        {
            Assert.Throws<InvalidDataException>(() => UpdatePackageManager.ExtractAndValidate(archivePath, root, new Version(2, 1, 0)));
            Assert.False(File.Exists(Path.Combine(Directory.GetParent(root)!.FullName, "escape.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void ExtractAndValidate_RejectsRootFolderWithWrongVersion()
    {
        var root = CreateTempDirectory();
        var archivePath = Path.Combine(root, "wrong-version.zip");
        File.WriteAllBytes(archivePath, CreatePackageArchive("2.0.0"));

        try
        {
            Assert.Throws<InvalidDataException>(() => UpdatePackageManager.ExtractAndValidate(archivePath, root, new Version(2, 1, 0)));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Apply_PreservesUserConfigurationAndCopiesAllPackageFiles()
    {
        var root = CreateTempDirectory();
        var package = Path.Combine(root, "package");
        var install = Path.Combine(root, "install");
        Directory.CreateDirectory(package);
        Directory.CreateDirectory(install);
        File.WriteAllText(Path.Combine(package, "appsettings.json"), "release defaults");
        File.WriteAllText(Path.Combine(install, "appsettings.json"), "user settings");
        File.WriteAllText(Path.Combine(package, "ConfigEditor.exe"), "new editor");
        File.WriteAllText(Path.Combine(package, "AutoRefreshHDR.exe"), "new app");
        Directory.CreateDirectory(Path.Combine(package, "Utils"));
        File.WriteAllText(Path.Combine(package, "Utils", "hdr_switch_tray.exe"), "new utility");

        try
        {
            UpdateInstaller.Apply(package, install);

            Assert.Equal("user settings", File.ReadAllText(Path.Combine(install, "appsettings.json")));
            Assert.Equal("new editor", File.ReadAllText(Path.Combine(install, "ConfigEditor.exe")));
            Assert.Equal("new utility", File.ReadAllText(Path.Combine(install, "Utils", "hdr_switch_tray.exe")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void Apply_RollsBackFilesWhenAReplacementFails()
    {
        var root = CreateTempDirectory();
        var package = Path.Combine(root, "package");
        var install = Path.Combine(root, "install");
        Directory.CreateDirectory(package);
        Directory.CreateDirectory(install);
        File.WriteAllText(Path.Combine(package, "a.txt"), "new content");
        File.WriteAllText(Path.Combine(package, "b.txt"), "cannot replace a directory");
        File.WriteAllText(Path.Combine(install, "a.txt"), "original content");
        Directory.CreateDirectory(Path.Combine(install, "b.txt"));

        try
        {
            Assert.ThrowsAny<Exception>(() => UpdateInstaller.Apply(package, install));
            Assert.Equal("original content", File.ReadAllText(Path.Combine(install, "a.txt")));
            Assert.True(Directory.Exists(Path.Combine(install, "b.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static GitHubUpdateService CreateService(string responseJson) =>
        new(new HttpClient(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(responseJson, Encoding.UTF8, "application/json")
        })), new Uri("https://api.github.test/releases/latest"));

    private static string CreateReleaseResponse(string tag) => CreateReleaseJson(tag, "AutoRefreshHDR-" + tag + ".zip");

    private static string CreateReleaseJson(string tag, string assetName) => $$"""
        {
          "tag_name": "{{tag}}",
          "name": "Test release",
          "body": "a",
          "html_url": "https://github.com/magpires/AutoRefreshHDR/releases/tag/{{tag}}",
          "draft": false,
          "prerelease": false,
          "assets": [
            {
              "name": "{{assetName}}",
              "browser_download_url": "https://github.com/magpires/AutoRefreshHDR/releases/download/{{tag}}/{{assetName}}",
              "size": 10,
              "digest": "sha256:{{new string('a', 64)}}"
            }
          ]
        }
        """;

    private static ReleaseUpdate CreateRelease(byte[] archive, Version version) => new(
        version,
        $"v{version}",
        "Test release",
        null,
        new Uri("https://github.com/magpires/AutoRefreshHDR/releases/tag/v" + version),
        new Uri("https://github.com/magpires/AutoRefreshHDR/releases/download/test/update.zip"),
        archive.Length,
        Convert.ToHexString(SHA256.HashData(archive)));

    private static byte[] CreatePackageArchive(string version)
    {
        using var output = new MemoryStream();
        using (var archive = new ZipArchive(output, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var file in new[] { "ConfigEditor.exe", "AutoRefreshHDR.exe", "AutoRefreshHDR.Updater.exe" })
            {
                var entry = archive.CreateEntry($"{version}/{file}");
                using var stream = entry.Open();
                stream.WriteByte(1);
            }
        }
        return output.ToArray();
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "AutoRefreshHDR.UpdateCore.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> _respond;

        public StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond)
            : this((request, _) => Task.FromResult(respond(request)))
        {
        }

        public StubHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> respond)
        {
            _respond = respond;
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            _respond(request, cancellationToken);
    }
}
