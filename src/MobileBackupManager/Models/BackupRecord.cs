namespace MobileBackupManager.Models;

public sealed record BackupRecord(
    long Id,
    string FileName,
    string SourceRelativePath,
    long SourceSize,
    string? DestinationPath,
    long? DestinationSize,
    string? SourceSha256,
    string? DestinationSha256,
    string Status,
    string? ErrorDetails,
    DateTimeOffset RecordedAt,
    string? DestinationFolder = null)
{
    public string DestinationDisplay => DestinationPath ?? DestinationFolder ?? "Not recorded";
}
