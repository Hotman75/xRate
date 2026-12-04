using System.Text.Json.Serialization;

namespace xRate.Core.Backup;

/// <summary>
/// Source-generated serialization of xrate-backup.json (no reflection: PublishTrimmed / AOT): indented,
/// enums written as strings, same property names as preferences.json.
/// </summary>
[JsonSourceGenerationOptions(WriteIndented = true, UseStringEnumConverter = true)]
[JsonSerializable(typeof(BackupFile))]
internal partial class BackupJsonContext : JsonSerializerContext
{
}
