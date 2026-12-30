using System.Text.Json.Serialization;

namespace VaultSync.Core.Config;

[JsonConverter(typeof(JsonStringEnumConverter<BackupArchiveCompression>))]
public enum BackupArchiveCompression
{
    Automatic,
    Fast,
    None
}

[JsonConverter(typeof(JsonStringEnumConverter<BackupProtectionFormat>))]
public enum BackupProtectionFormat
{
    VaultSync,
    PortableZipAes
}
