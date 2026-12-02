using System.IO;
using VaultSync.Core.Tests.TestSupport;
using VaultSync.UI.Infrastructure;
using VaultSync.UI.Services;
using Xunit;

namespace VaultSync.Core.Tests;

public sealed class AutoStartServiceTests
{
    [Fact]
    public void ResolveMacUserHome_PrefersUserProfileOverDocumentsAndEnvironmentFallbacks()
    {
        string expected = Path.GetFullPath(Path.Combine(Path.DirectorySeparatorChar.ToString(), "Users", "test"));

        string actual = AutoStartService.ResolveMacUserHome(
            expected,
            Path.Combine(expected, "fallback"));

        Assert.Equal(expected, actual);
        Assert.Equal(
            Path.Combine(expected, "Library", "LaunchAgents"),
            Path.Combine(actual, "Library", "LaunchAgents"));
    }

    [Fact]
    public void ResolveMacUserHome_UsesHomeEnvironmentWhenUserProfileIsUnavailable()
    {
        string expected = Path.GetFullPath(Path.Combine(Path.DirectorySeparatorChar.ToString(), "Users", "fallback"));

        string actual = AutoStartService.ResolveMacUserHome(null, expected);

        Assert.Equal(expected, actual);
    }

    [Fact]
    public void LaunchCtlInspection_IsSilentAndDoesNotUseTheShell()
    {
        var startInfo = AutoStartService.CreateLaunchCtlStartInfo("print gui/501/com.vaultsync.autostart");

        Assert.Equal("/bin/launchctl", startInfo.FileName);
        Assert.True(startInfo.RedirectStandardOutput);
        Assert.True(startInfo.RedirectStandardError);
        Assert.False(startInfo.UseShellExecute);
        Assert.True(startInfo.CreateNoWindow);
    }

    [Fact]
    public void AppImageDownloadInTemporaryStorageIsNotUsedForAutostart()
    {
        using var root = new TempDirectory();
        string download = Path.Combine(root.Path, "VaultSync.AppImage");
        File.WriteAllBytes(download, "\u007fELF\0\0\0\0AI\u0002"u8.ToArray());
        string mount = Path.Combine(root.Path, ".mount_VaultSync");
        Assert.True(LinuxAppImageInstallation.IsTemporary(mount));
        Assert.Null(LinuxAppImageInstallation.ResolveImage(download, mount, Path.Combine(mount, "usr", "bin")));
    }

    [Fact]
    public void AppImageDesktopCommandQuotesSpacesInOrdinaryPaths()
    {
        Assert.Equal("\"/home/user/My tools/VaultSync.AppImage\"",
            LinuxAppImageInstallation.DesktopExecutable("/home/user/My tools/VaultSync.AppImage"));
    }

    [Theory]
    [InlineData("/home/user/100% tools/VaultSync.AppImage")]
    [InlineData("/home/user/folder\\name/VaultSync.AppImage")]
    [InlineData("/home/user/version=3%/VaultSync.AppImage")]
    public void AppImageDesktopCommandPassesSpecialPathsAsData(string path)
    {
        string command = LinuxAppImageInstallation.DesktopExecutable(path);

        Assert.StartsWith("/bin/sh -c ", command);
        Assert.DoesNotContain(path, command);
        string encoded = command[(command.LastIndexOf(' ') + 1)..];
        Assert.Equal(path, System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(encoded)));
    }

    [Fact]
    public void AppImageAutostartKeepsSystemdFromRescanningShellEscapes()
    {
        string command = LinuxAppImageInstallation.DesktopExecutable("/home/user/50% John's tools/VaultSync.AppImage", forAutostart: true);

        Assert.StartsWith("/bin/sh -c \"echo ", command);
        Assert.DoesNotContain('\\', command);
        Assert.DoesNotContain('$', command);
        string encoded = command.Split(' ')[3];
        Assert.Equal("exec '/home/user/50% John'\\''s tools/VaultSync.AppImage'\n",
            System.Text.Encoding.UTF8.GetString(System.Convert.FromBase64String(encoded)));
    }

    [Theory]
    [InlineData("/Users/test/source/VaultSync/src/VaultSync.UI/bin/Debug/net10.0/")]
    [InlineData("C:\\source\\VaultSync\\src\\VaultSync.UI\\bin\\Release\\net10.0\\publish")]
    public void DevelopmentOutputDirectory_IsRecognized(string directory)
    {
        Assert.True(AutoStartService.IsDevelopmentOutputDirectory(directory));
    }

    [Theory]
    [InlineData("/Applications/VaultSync.app/Contents/MacOS/")]
    [InlineData("C:\\Program Files\\VaultSync\\")]
    [InlineData("/opt/vaultsync/")]
    public void InstalledOutputDirectory_IsNotTreatedAsDevelopment(string directory)
    {
        Assert.False(AutoStartService.IsDevelopmentOutputDirectory(directory));
    }
}
