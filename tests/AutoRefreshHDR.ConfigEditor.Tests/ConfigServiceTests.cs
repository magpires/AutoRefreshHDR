using System.ComponentModel;
using ConfigEditor.Services;

namespace AutoRefreshHDR.ConfigEditor.Tests;

public sealed class ConfigServiceTests
{
    [Fact]
    public void EnsureMainAppRunning_DoesNotStartWhenAlreadyRunning()
    {
        var tempDir = CreateTempDirectory();
        var executablePath = Path.Combine(tempDir, "AutoRefreshHDR.exe");
        File.WriteAllText(executablePath, string.Empty);

        var startCalled = false;
        var service = new ConfigService();

        try
        {
            var started = service.EnsureMainAppRunning(
                tempDir,
                isMainAppRunning: () => true,
                startMainApp: _ => startCalled = true);

            Assert.False(started);
            Assert.False(startCalled);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void EnsureMainAppRunning_DoesNothingWhenExecutableIsMissing()
    {
        var tempDir = CreateTempDirectory();
        var startCalled = false;
        var service = new ConfigService();

        try
        {
            var started = service.EnsureMainAppRunning(
                tempDir,
                isMainAppRunning: () => false,
                startMainApp: _ => startCalled = true);

            Assert.False(started);
            Assert.False(startCalled);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void EnsureMainAppRunning_StartsExecutableWhenNotRunningAndPresent()
    {
        var tempDir = CreateTempDirectory();
        var executablePath = Path.Combine(tempDir, "AutoRefreshHDR.exe");
        File.WriteAllText(executablePath, string.Empty);

        string? startedPath = null;
        var service = new ConfigService();

        try
        {
            var started = service.EnsureMainAppRunning(
                tempDir,
                isMainAppRunning: () => false,
                startMainApp: path => startedPath = path);

            Assert.True(started);
            Assert.Equal(executablePath, startedPath);
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void EnsureMainAppRunning_PropagatesLaunchErrors()
    {
        var tempDir = CreateTempDirectory();
        var executablePath = Path.Combine(tempDir, "AutoRefreshHDR.exe");
        File.WriteAllText(executablePath, string.Empty);

        var service = new ConfigService();

        try
        {
            Assert.Throws<Win32Exception>(() => service.EnsureMainAppRunning(
                tempDir,
                isMainAppRunning: () => false,
                startMainApp: _ => throw new Win32Exception("Access denied")));
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    private static string CreateTempDirectory()
    {
        var path = Path.Combine(Path.GetTempPath(), "AutoRefreshHDR.ConfigEditor.Tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
