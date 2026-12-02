using System;
using System.IO;
using Microsoft.Win32;
using System.Runtime.Versioning;
using System.Security;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using VaultSync.UI.Services;

namespace VaultSync.UI.Infrastructure
{
    public static class AutoStartService
    {
        private const string WindowsRunKey = "Software\\Microsoft\\Windows\\CurrentVersion\\Run";
        private const string AppId = "VaultSync";

        public static void SetLaunchOnLogin(bool enable)
        {
            // `dotnet run` and IDE launches use a build output as the process path.
            // They must not replace an installed application's login registration
            // with a transient bin/Debug or bin/Release executable.
            if (IsDevelopmentOutputDirectory(AppContext.BaseDirectory))
                return;

            try
            {
                if (OperatingSystem.IsWindows())
                {
                    SetWindowsAutoStart(enable);
                }
                else if (OperatingSystem.IsMacOS())
                {
                    SetMacAutoStart(enable);
                }
                else if (OperatingSystem.IsLinux())
                {
                    SetLinuxAutoStart(enable);
                }
            }
            catch (Exception ex)
            {
                DiagnosticsLogger.RecordException("Launch-on-login update failed", ex);
            }
        }

        internal static bool IsDevelopmentOutputDirectory(string? directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
                return false;

            string[] segments = directory.Replace('\\', '/').Split(
                '/',
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            for (int index = 0; index + 2 < segments.Length; index++)
            {
                if (!segments[index].Equals("bin", StringComparison.OrdinalIgnoreCase))
                    continue;

                bool buildConfiguration =
                    segments[index + 1].Equals("Debug", StringComparison.OrdinalIgnoreCase) ||
                    segments[index + 1].Equals("Release", StringComparison.OrdinalIgnoreCase);
                if (buildConfiguration && segments[index + 2].StartsWith("net", StringComparison.OrdinalIgnoreCase))
                    return true;
            }

            return false;
        }

        private static string GetExecutablePath()
        {
            string? path = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(path))
            {
                path = System.Diagnostics.Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
            }
            return path;
        }

        private static (string FileName, string[] Args) GetLaunchCommand()
        {
            string exe = GetExecutablePath();
            if (string.IsNullOrWhiteSpace(exe))
                return (string.Empty, Array.Empty<string>());

            string baseDir = AppContext.BaseDirectory;
            string dllPath = Path.Combine(baseDir, "VaultSync.UI.dll");

            if (exe.EndsWith("dotnet", StringComparison.OrdinalIgnoreCase) && File.Exists(dllPath))
            {
                return (exe, [dllPath]);
            }

            if (File.Exists(exe))
            {
                return (exe, Array.Empty<string>());
            }

            if (File.Exists(dllPath))
            {
                return ("dotnet", new[] { dllPath });
            }

            return (string.Empty, Array.Empty<string>());
        }

        [SupportedOSPlatform("windows")]
        private static void SetWindowsAutoStart(bool enable)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(WindowsRunKey, writable: true)
                           ?? Registry.CurrentUser.CreateSubKey(WindowsRunKey);
            if (key is null)
                return;

            if (enable)
            {
                (string fileName, string[] args) = GetLaunchCommand();
                if (string.IsNullOrWhiteSpace(fileName))
                    return;

                string command = BuildCommandLine(fileName, args);
                key.SetValue(AppId, command);
            }
            else
            {
                if (key.GetValue(AppId) != null)
                    key.DeleteValue(AppId, throwOnMissingValue: false);
            }
        }

        private static void SetMacAutoStart(bool enable)
        {
            string home = ResolveMacUserHome(
                Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
                Environment.GetEnvironmentVariable("HOME"));
            if (string.IsNullOrWhiteSpace(home))
                return;

            string agentDir = Path.Combine(home, "Library", "LaunchAgents");
            string plistPath = Path.Combine(agentDir, "com.vaultsync.autostart.plist");
            string? uid = GetMacUid();
            string personal = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            string? legacyPlistPath = string.IsNullOrWhiteSpace(personal)
                ? null
                : Path.Combine(personal, "Library", "LaunchAgents", "com.vaultsync.autostart.plist");

            RemoveLegacyMacAutoStart(legacyPlistPath, plistPath, uid);

            if (!enable)
            {
                if (File.Exists(plistPath))
                {
                    if (!string.IsNullOrWhiteSpace(uid))
                    {
                        TryLaunchCtl($"bootout gui/{uid} \"{plistPath}\"");
                        TryLaunchCtl($"disable gui/{uid}/com.vaultsync.autostart");
                    }
                    File.Delete(plistPath);
                }
                return;
            }

            Directory.CreateDirectory(agentDir);
            (string fileName, string[] launchArgs) = GetLaunchCommand();
            if (string.IsNullOrWhiteSpace(fileName))
                return;

            string[] args = [fileName, .. launchArgs];
            string programArgs = string.Join(
                Environment.NewLine,
                args.Select(arg => $"      <string>{XmlEscape(arg)}</string>"));
            string plist = $@"<?xml version=""1.0"" encoding=""UTF-8""?>
<!DOCTYPE plist PUBLIC ""-//Apple//DTD PLIST 1.0//EN"" ""http://www.apple.com/DTDs/PropertyList-1.0.dtd"">
<plist version=""1.0"">
  <dict>
    <key>Label</key><string>com.vaultsync.autostart</string>
    <key>ProgramArguments</key>
    <array>
{programArgs}
    </array>
    <key>WorkingDirectory</key><string>{XmlEscape(AppContext.BaseDirectory)}</string>
    <key>RunAtLoad</key><true/>
  </dict>
</plist>";
            bool plistChanged = !File.Exists(plistPath) ||
                !string.Equals(File.ReadAllText(plistPath), plist, StringComparison.Ordinal);
            if (plistChanged)
                File.WriteAllText(plistPath, plist);

            if (string.IsNullOrWhiteSpace(uid))
                return;

            TryLaunchCtl($"enable gui/{uid}/com.vaultsync.autostart");
            if (!plistChanged && TryLaunchCtl($"print gui/{uid}/com.vaultsync.autostart"))
                return;

            // Reload only when registration is absent or its launch command changed.
            TryLaunchCtl($"bootout gui/{uid}/com.vaultsync.autostart");
            TryLaunchCtl($"bootstrap gui/{uid} \"{plistPath}\"");
        }

        internal static string ResolveMacUserHome(string? userProfile, string? homeEnvironment)
        {
            if (!string.IsNullOrWhiteSpace(userProfile))
                return Path.GetFullPath(userProfile);
            if (!string.IsNullOrWhiteSpace(homeEnvironment))
                return Path.GetFullPath(homeEnvironment);
            return string.Empty;
        }

        private static void RemoveLegacyMacAutoStart(
            string? legacyPlistPath,
            string canonicalPlistPath,
            string? uid)
        {
            if (string.IsNullOrWhiteSpace(legacyPlistPath) ||
                string.Equals(
                    Path.GetFullPath(legacyPlistPath),
                    Path.GetFullPath(canonicalPlistPath),
                    StringComparison.Ordinal))
            {
                return;
            }

            if (!File.Exists(legacyPlistPath))
                return;

            if (!string.IsNullOrWhiteSpace(uid))
                TryLaunchCtl($"bootout gui/{uid} \"{legacyPlistPath}\"");

            File.Delete(legacyPlistPath);
            DeleteDirectoryIfEmpty(Path.GetDirectoryName(legacyPlistPath));
        }

        private static void DeleteDirectoryIfEmpty(string? directory)
        {
            if (string.IsNullOrWhiteSpace(directory) || !Directory.Exists(directory))
                return;

            if (!Directory.EnumerateFileSystemEntries(directory).Any())
                Directory.Delete(directory);
        }

        private static string? GetMacUid()
        {
            try
            {
                string? uid = Environment.GetEnvironmentVariable("UID");
                if (string.IsNullOrWhiteSpace(uid))
                {
                    using var id = Process.Start(new ProcessStartInfo
                    {
                        FileName = "/usr/bin/id",
                        Arguments = "-u",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    });
                    uid = id?.StandardOutput.ReadToEnd().Trim();
                }

                if (string.IsNullOrWhiteSpace(uid))
                    return null;

                return uid;
            }
            catch
            {
                // Swallow errors; LaunchAgent will still load on next login.
                return null;
            }
        }

        private static bool TryLaunchCtl(string arguments)
        {
            try
            {
                using var proc = Process.Start(CreateLaunchCtlStartInfo(arguments));
                if (proc is null)
                    return false;

                // Drain both streams while launchctl runs. In particular, `launchctl print`
                // can produce enough output to block if redirected output is only read after
                // the process exits. Registration inspection is intentionally silent during
                // normal application startup.
                Task<string> stdout = proc.StandardOutput.ReadToEndAsync();
                Task<string> stderr = proc.StandardError.ReadToEndAsync();
                if (!proc.WaitForExit(3000))
                {
                    try
                    {
                        proc.Kill(entireProcessTree: true);
                    }
                    catch
                    {
                        // Best effort: the launchctl probe will be retried on the next launch.
                    }
                    return false;
                }

                _ = Task.WaitAll([stdout, stderr], 1000);
                return proc.HasExited && proc.ExitCode == 0;
            }
            catch
            {
                // Swallow errors; LaunchAgent will still load on next login.
                return false;
            }
        }

        internal static ProcessStartInfo CreateLaunchCtlStartInfo(string arguments)
        {
            return new ProcessStartInfo
            {
                FileName = "/bin/launchctl",
                Arguments = arguments,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };
        }

        private static string XmlEscape(string value)
        {
            return SecurityElement.Escape(value) ?? string.Empty;
        }

        private static void SetLinuxAutoStart(bool enable)
        {
            string configDir = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrWhiteSpace(configDir))
                return;

            string autostartDir = Path.Combine(configDir, "autostart");
            string desktopPath = Path.Combine(autostartDir, "vaultsync.desktop");

            if (!enable)
            {
                if (File.Exists(desktopPath))
                {
                    File.Delete(desktopPath);
                }
                return;
            }

            string? image = LinuxAppImageInstallation.CurrentImage();
            string execLine;
            if (image is not null)
            {
                execLine = LinuxAppImageInstallation.DesktopExecutable(image, forAutostart: true);
            }
            else
            {
                (string fileName, string[] args) = GetLaunchCommand();
                if (string.IsNullOrWhiteSpace(fileName) || LinuxAppImageInstallation.IsTemporary(fileName))
                    return;
                execLine = BuildCommandLine(fileName, args);
            }

            Directory.CreateDirectory(autostartDir);
            string desktop = $"[Desktop Entry]\nType=Application\nName=VaultSync\nExec={execLine}\nX-GNOME-Autostart-enabled=true\n";
            File.WriteAllText(desktopPath, desktop);
        }

        private static string BuildCommandLine(string fileName, string[] args)
        {
            System.Collections.Generic.IEnumerable<string> parts = [fileName, .. args];
            return string.Join(" ", parts.Select(QuoteArgument));
        }

        private static string QuoteArgument(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return "\"\"";

            if (!value.Any(char.IsWhiteSpace) && !value.Contains('"'))
                return value;

            return $"\"{value.Replace("\"", "\\\"")}\"";
        }
    }
}
