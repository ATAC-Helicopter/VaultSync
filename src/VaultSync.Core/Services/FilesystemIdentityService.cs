using Microsoft.Win32.SafeHandles;
using System.Runtime.InteropServices;

namespace VaultSync.Core.Services;

// Valid only within one scan. Never use as a persistent project identifier.
public readonly record struct DirectoryIdentity(ulong Device, ulong Inode);

public interface IFilesystemIdentityService
{
    DirectoryIdentity? Observe(string directory);
}

public sealed class FilesystemIdentityService : IFilesystemIdentityService
{
    public DirectoryIdentity? Observe(string directory)
    {
        try
        {
            if (OperatingSystem.IsWindows())
            {
                const uint backupSemantics = 0x02000000;
                using var handle = CreateFileW(directory, 0, FileShare.ReadWrite | FileShare.Delete,
                    IntPtr.Zero, FileMode.Open, backupSemantics, IntPtr.Zero);
                if (!handle.IsInvalid && GetFileInformationByHandle(handle, out var info))
                {
                    ulong index = ((ulong)info.High << 32) | info.Low;
                    if (index != 0 && info.Volume != 0)
                        return new(info.Volume, index);
                }
            }
            else if (OperatingSystem.IsLinux())
            {
                const uint inode = 0x100;
                if (Statx(-100, directory, 0, inode, out var stat) == 0 &&
                    (stat.Mask & inode) != 0 && stat.Inode != 0)
                    return new(((ulong)stat.Major << 32) | stat.Minor, stat.Inode);
            }
            else if (OperatingSystem.IsMacOS())
            {
                DarwinStat stat;
                int error = RuntimeInformation.ProcessArchitecture == Architecture.X64
                    ? Stat64(directory, out stat) : Stat(directory, out stat);
                if (error == 0 && stat.Inode != 0)
                    return new(stat.Device, stat.Inode);
            }
        }
        catch (EntryPointNotFoundException) { }
        catch (DllNotFoundException) { }
        return null;
    }

    [StructLayout(LayoutKind.Explicit, Size = 256)]
    private struct LinuxStat
    {
        [FieldOffset(0)] public uint Mask;
        [FieldOffset(32)] public ulong Inode;
        [FieldOffset(136)] public uint Major;
        [FieldOffset(140)] public uint Minor;
    }

    [StructLayout(LayoutKind.Explicit, Size = 144)]
    private struct DarwinStat
    {
        [FieldOffset(0)] public uint Device;
        [FieldOffset(8)] public ulong Inode;
    }

    [StructLayout(LayoutKind.Explicit, Size = 52)]
    private struct FileInfoNative
    {
        [FieldOffset(28)] public uint Volume;
        [FieldOffset(44)] public uint High;
        [FieldOffset(48)] public uint Low;
    }

    [DllImport("libc", EntryPoint = "statx")]
    private static extern int Statx(int fd, string path, int flags, uint mask, out LinuxStat stat);
    [DllImport("libSystem.B.dylib", EntryPoint = "stat")]
    private static extern int Stat(string path, out DarwinStat stat);
    [DllImport("libSystem.B.dylib", EntryPoint = "stat$INODE64")]
    private static extern int Stat64(string path, out DarwinStat stat);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, ExactSpelling = true)]
    private static extern SafeFileHandle CreateFileW(string path, uint access, FileShare share,
        IntPtr security, FileMode mode, uint flags, IntPtr template);
    [DllImport("kernel32.dll")]
    private static extern bool GetFileInformationByHandle(SafeFileHandle handle, out FileInfoNative info);
}
