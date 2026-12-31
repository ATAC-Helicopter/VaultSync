using System.IO.Compression;
using ICSharpCode.SharpZipLib;
using ICSharpCode.SharpZipLib.Zip;
using VaultSync.Core.Config;
using AesZipFile = ICSharpCode.SharpZipLib.Zip.ZipFile;

namespace VaultSync.Core.Services;

internal static class PortableAesZipService
{
    public const string Algorithm = "zip-aes-256";
    public const string KdfProfile = "winzip-aes";

    public static void Encrypt(string inputPath, string outputPath, string password,
        BackupArchiveCompression compression, CancellationToken ct)
    {
        using ZipArchive source = System.IO.Compression.ZipFile.OpenRead(inputPath);
        if (source.Entries.Count == 0)
            throw new InvalidOperationException("A portable encrypted ZIP requires at least one file.");

        using var output = File.Open(outputPath, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None);
        using var zip = new ZipOutputStream(output) { Password = password, NameTransform = null };
        byte[] buffer = new byte[128 * 1024];
        foreach (ZipArchiveEntry sourceEntry in source.Entries)
        {
            ct.ThrowIfCancellationRequested();
            CompressionLevel level = BackupService.ResolveArchiveCompressionLevel(sourceEntry.FullName, compression);
            zip.SetLevel(level == CompressionLevel.Optimal ? 6 : 1);
            var entry = new ZipEntry(sourceEntry.FullName.Replace(Path.DirectorySeparatorChar, '/'))
            {
                AESKeySize = 256,
                CompressionMethod = level == CompressionLevel.NoCompression ? CompressionMethod.Stored : CompressionMethod.Deflated,
                DateTime = sourceEntry.LastWriteTime.DateTime,
                IsUnicodeText = true,
                Size = sourceEntry.Length
            };
            zip.PutNextEntry(entry);
            using Stream input = sourceEntry.Open();
            CopyEntry(input, zip, buffer, sourceEntry.Length, ct);
            zip.CloseEntry();
        }

        zip.Finish();
    }

    public static void Decrypt(string inputPath, string outputPath, string password, CancellationToken ct)
    {
        try
        {
            using var source = new AesZipFile(inputPath) { Password = password };
            if (source.Count > BackupArchiveCryptoService.MaxRestorableZipEntries)
                throw new InvalidDataException("Archive contains too many entries.");

            using var output = File.Open(outputPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
            using var zip = new ZipArchive(output, ZipArchiveMode.Create);
            byte[] buffer = new byte[128 * 1024];
            bool authenticatedFile = false;
            long remainingBytes = BackupArchiveCryptoService.MaxRestorableZipBytes;
            foreach (ZipEntry sourceEntry in source)
            {
                ct.ThrowIfCancellationRequested();
                if (!sourceEntry.IsCrypted || sourceEntry.AESKeySize != 256 || sourceEntry.Size < 0)
                    throw new InvalidDataException("Invalid portable encrypted ZIP entry.");
                if (sourceEntry.Size > remainingBytes)
                    throw new InvalidDataException("Archive extracted size exceeds the supported limit.");
                remainingBytes -= sourceEntry.Size;

                ZipArchiveEntry entry = zip.CreateEntry(sourceEntry.Name, CompressionLevel.NoCompression);
                entry.LastWriteTime = new DateTimeOffset(sourceEntry.DateTime);
                using Stream input = source.GetInputStream(sourceEntry);
                using Stream destination = entry.Open();
                CopyEntry(input, destination, buffer, sourceEntry.Size, ct);
                authenticatedFile |= sourceEntry.IsFile;
            }

            if (!authenticatedFile)
                throw new InvalidDataException("No encrypted file was found in the ZIP archive.");
        }
        catch (Exception ex) when (ex is SharpZipBaseException or EndOfStreamException)
        {
            throw new InvalidOperationException(BackupArchiveCryptoService.InvalidPasswordOrCorruptedMessage, ex);
        }
    }

    private static void CopyEntry(Stream source, Stream destination, byte[] buffer, long length, CancellationToken ct)
    {
        long remaining = length;
        while (true)
        {
            ct.ThrowIfCancellationRequested();
            int read = source.Read(buffer, 0, (int)Math.Min(buffer.Length, remaining == 0 ? 1 : remaining));
            if (read == 0 && remaining == 0)
                return;
            if (read == 0 || read > remaining)
                throw new InvalidDataException("ZIP entry size does not match its header.");

            ct.ThrowIfCancellationRequested();
            destination.Write(buffer, 0, read);
            remaining -= read;
        }
    }
}
