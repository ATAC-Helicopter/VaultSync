using System;
using System.Diagnostics;
using System.IO;
using System.Security.Cryptography;
using VaultSync.UI.Services;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.ViewModels;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class LinuxInstallerHandoffTests
{
    [Fact]
    public void SuccessfulDebianInstall_AllowsShutdownOnlyAfterCompletion()
    {
        AppViewModel.InstallerLaunchResult result = AppViewModel.ClassifyDebianInstallerExitCode(0);

        Assert.True(result.Success);
        Assert.True(result.Completed);
        Assert.True(result.ShouldShutdown);
        Assert.False(result.RelaunchAfterShutdown);
        Assert.Null(result.RelaunchPath);
    }

    [Fact]
    public void SuccessfulDebianInstall_RestartsInstalledExecutableWhenKnown()
    {
        AppViewModel.InstallerLaunchResult result = AppViewModel.ClassifyDebianInstallerExitCode(
            0,
            "/opt/vaultsync/VaultSync.UI");

        Assert.True(result.Success);
        Assert.True(result.Completed);
        Assert.True(result.ShouldShutdown);
        Assert.True(result.RelaunchAfterShutdown);
        Assert.Equal("/opt/vaultsync/VaultSync.UI", result.RelaunchPath);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(126)]
    [InlineData(127)]
    public void FailedOrCancelledDebianInstall_KeepsApplicationRunning(int exitCode)
    {
        AppViewModel.InstallerLaunchResult result = AppViewModel.ClassifyDebianInstallerExitCode(exitCode);

        Assert.False(result.Success);
        Assert.True(result.Completed);
        Assert.False(result.ShouldShutdown);
        Assert.False(result.RelaunchAfterShutdown);
        Assert.False(string.IsNullOrWhiteSpace(result.ErrorMessage));
    }

    [Fact]
    public void DeferredRelaunch_WaitsForCurrentProcessBeforeStartingExecutable()
    {
        ProcessStartInfo startInfo = AppViewModel.CreateDeferredRelaunchStartInfo(
            "/opt/vaultsync/VaultSync.UI",
            12345);

        Assert.Equal("/bin/sh", startInfo.FileName);
        Assert.False(startInfo.UseShellExecute);
        Assert.Equal(Path.GetDirectoryName("/opt/vaultsync/VaultSync.UI"), startInfo.WorkingDirectory);
        Assert.Contains("kill -0", string.Join(" ", startInfo.ArgumentList));
        Assert.Contains("12345", startInfo.ArgumentList);
        Assert.Contains("/opt/vaultsync/VaultSync.UI", startInfo.ArgumentList);
    }

    [Fact]
    public void AppImageFallbackInstallsTheVerifiedFileAndMigratesTheExistingLaunchers()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var root = new TempDirectory();
        string home = root.Path;
        string data = Path.Combine(home, "data with spaces");
        string bin = Directory.CreateDirectory(Path.Combine(home, ".local", "bin")).FullName;
        string application = Directory.CreateDirectory(Path.Combine(data, "io.github.atachelicopter.vaultsync")).FullName;
        string legacy = Path.Combine(application, "VaultSync.UI");
        string alias = Path.Combine(bin, "vaultsync");
        File.WriteAllText(legacy, "old launch target");
        File.CreateSymbolicLink(alias, legacy);
        string source = Path.Combine(home, "update.download");
        byte[] payload = "verified AppImage fixture"u8.ToArray();
        File.WriteAllBytes(source, payload);

        string installed = LinuxAppImageInstallation.Install(source, payload.Length,
            Convert.ToHexString(SHA256.HashData(payload)), null, data, home);

        Assert.Equal(Path.Combine(application, "VaultSync.AppImage"), installed);
        Assert.Equal(payload, File.ReadAllBytes(installed));
        Assert.True(File.GetUnixFileMode(installed).HasFlag(UnixFileMode.UserExecute));
        Assert.True(File.Exists(legacy));
        Assert.Equal(installed, File.ResolveLinkTarget(alias, false)?.FullName);
        string desktop = File.ReadAllText(Path.Combine(data, "applications", "io.github.atachelicopter.vaultsync.desktop"));
        Assert.Contains($"Exec=\"{installed}\" %U", desktop);
    }

    [Fact]
    public void AppImageUpdateKeepsTheOldFileAfterVerificationFailureAndReusesItsPathOnSuccess()
    {
        if (!OperatingSystem.IsLinux()) return;
        using var root = new TempDirectory();
        string current = Path.Combine(root.Path, "Existing.AppImage");
        string source = Path.Combine(root.Path, "update.download");
        byte[] old = "running image"u8.ToArray();
        byte[] update = "updated image"u8.ToArray();
        File.WriteAllBytes(current, old);
        File.WriteAllBytes(source, update);
        string unrelatedDigest = Convert.ToHexString(SHA256.HashData(old));

        Assert.Throws<InvalidDataException>(() =>
        {
            if (OperatingSystem.IsLinux())
                LinuxAppImageInstallation.Install(source, update.Length, unrelatedDigest, current, root.Path, root.Path);
        });
        Assert.Equal(old, File.ReadAllBytes(current));
        Assert.Equal(2, Directory.GetFiles(root.Path).Length);

        string installed = LinuxAppImageInstallation.Install(source, update.Length,
            Convert.ToHexString(SHA256.HashData(update)), current, root.Path, root.Path);

        Assert.Equal(current, installed);
        Assert.Equal(update, File.ReadAllBytes(current));
        Assert.False(Directory.Exists(Path.Combine(root.Path, "applications")));
    }

    [Fact]
    public void ProtectedLinuxRuntime_RequiresInstallerFallback()
    {
        if (!OperatingSystem.IsLinux())
            return;

        using var root = new TempDirectory();
        string runtimeDirectory = Path.Combine(root.Path, "protected-runtime");
        Directory.CreateDirectory(runtimeDirectory);
        File.SetUnixFileMode(
            runtimeDirectory,
            UnixFileMode.UserRead | UnixFileMode.UserExecute |
            UnixFileMode.GroupRead | UnixFileMode.GroupExecute |
            UnixFileMode.OtherRead | UnixFileMode.OtherExecute);

        try
        {
            Assert.True(AppViewModel.PatchInstallRequiresInstallerFallback(runtimeDirectory));
        }
        finally
        {
            File.SetUnixFileMode(
                runtimeDirectory,
                UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute);
        }
    }

    [Fact]
    public void WritableLinuxRuntime_AllowsPatchInstall()
    {
        if (!OperatingSystem.IsLinux())
            return;

        using var root = new TempDirectory();
        string runtimeDirectory = Path.Combine(root.Path, "writable-runtime");
        Directory.CreateDirectory(runtimeDirectory);

        Assert.False(AppViewModel.PatchInstallRequiresInstallerFallback(runtimeDirectory));
    }

    [Fact]
    public void MacOsDiskImageInstaller_DoesNotCloseRunningApplication()
    {
        if (!OperatingSystem.IsMacOS())
            return;

        Assert.False(AppViewModel.InstallerMediaRequiresShutdown("/tmp/VaultSync-1.8.8-macos-apple-silicon.dmg"));
    }

    [Theory]
    [InlineData("/tmp/VaultSync-1.8.9-linux-arm64.tar.gz")]
    [InlineData("/tmp/VaultSync-1.8.9-linux-x64.TAR.GZ")]
    public void LinuxArchiveMedia_DoesNotCloseRunningApplication(string installerPath)
    {
        if (OperatingSystem.IsLinux())
            Assert.False(AppViewModel.InstallerMediaRequiresShutdown(installerPath));
    }

    [Theory]
    [InlineData("/tmp/VaultSync-1.8.8-windows-x64-setup.exe")]
    [InlineData("/tmp/VaultSync-1.8.8-linux-x64.AppImage")]
    public void NonDiskImageInstaller_ClosesRunningApplication(string installerPath)
    {
        Assert.True(AppViewModel.InstallerMediaRequiresShutdown(installerPath));
    }
}
