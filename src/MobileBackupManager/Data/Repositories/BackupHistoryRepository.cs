using System.IO;
using Microsoft.Data.Sqlite;
using MobileBackupManager.Models;

namespace MobileBackupManager.Data.Repositories;

public sealed class BackupHistoryRepository
{
    private readonly string _connectionString;

    public BackupHistoryRepository(string databasePath)
    {
        var fullPath = Path.GetFullPath(databasePath);
        Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
        _connectionString = new SqliteConnectionStringBuilder { DataSource = fullPath }.ToString();
    }

    public async Task<long> AddAsync(BackupRecord record, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureSchemaAsync(connection, cancellationToken);

        await using var transaction = await connection.BeginTransactionAsync(cancellationToken);
        await using var command = connection.CreateCommand();
        command.Transaction = (SqliteTransaction)transaction;
        command.CommandText = """
            INSERT INTO BackupRecords
                (FileName, SourceRelativePath, SourceSize, DestinationPath, DestinationFolder, DestinationSize,
                 SourceSha256, DestinationSha256, Status, ErrorDetails, RecordedAt)
            VALUES
                ($fileName, $sourceRelativePath, $sourceSize, $destinationPath, $destinationFolder, $destinationSize,
                 $sourceSha256, $destinationSha256, $status, $errorDetails, $recordedAt);
            SELECT last_insert_rowid();
            """;
        command.Parameters.AddWithValue("$fileName", record.FileName);
        command.Parameters.AddWithValue("$sourceRelativePath", record.SourceRelativePath);
        command.Parameters.AddWithValue("$sourceSize", record.SourceSize);
        AddNullable(command, "$destinationPath", record.DestinationPath);
        AddNullable(command, "$destinationFolder", record.DestinationFolder);
        AddNullable(command, "$destinationSize", record.DestinationSize);
        AddNullable(command, "$sourceSha256", record.SourceSha256);
        AddNullable(command, "$destinationSha256", record.DestinationSha256);
        command.Parameters.AddWithValue("$status", record.Status);
        AddNullable(command, "$errorDetails", record.ErrorDetails);
        command.Parameters.AddWithValue("$recordedAt", record.RecordedAt.ToUniversalTime().ToString("O"));

        var id = (long)(await command.ExecuteScalarAsync(cancellationToken) ?? 0L);
        await transaction.CommitAsync(cancellationToken);
        return id;
    }

    public async Task<IReadOnlyList<BackupRecord>> GetRecentAsync(int limit = 100, CancellationToken cancellationToken = default)
    {
        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureSchemaAsync(connection, cancellationToken);

        await using var command = connection.CreateCommand();
        command.CommandText = """
                     SELECT Id, FileName, SourceRelativePath, SourceSize, DestinationPath, DestinationSize,
                         SourceSha256, DestinationSha256, Status, ErrorDetails, RecordedAt, DestinationFolder
            FROM BackupRecords
            ORDER BY Id DESC
            LIMIT $limit;
            """;
        command.Parameters.AddWithValue("$limit", Math.Clamp(limit, 1, 1000));

        var records = new List<BackupRecord>();
        await using var reader = await command.ExecuteReaderAsync(cancellationToken);
        while (await reader.ReadAsync(cancellationToken))
        {
            records.Add(new BackupRecord(
                reader.GetInt64(0),
                reader.GetString(1),
                reader.GetString(2),
                reader.GetInt64(3),
                reader.IsDBNull(4) ? null : reader.GetString(4),
                reader.IsDBNull(5) ? null : reader.GetInt64(5),
                reader.IsDBNull(6) ? null : reader.GetString(6),
                reader.IsDBNull(7) ? null : reader.GetString(7),
                reader.GetString(8),
                reader.IsDBNull(9) ? null : reader.GetString(9),
                DateTimeOffset.Parse(reader.GetString(10), System.Globalization.CultureInfo.InvariantCulture),
                reader.IsDBNull(11) ? null : reader.GetString(11)));
        }

        return records;
    }

    public async Task<IReadOnlyDictionary<string, BackupRecord>> GetLatestBySourcePathsAsync(
        IReadOnlyCollection<string> sourceRelativePaths,
        CancellationToken cancellationToken = default)
    {
        var latestRecords = new Dictionary<string, BackupRecord>(StringComparer.OrdinalIgnoreCase);
        if (sourceRelativePaths.Count == 0)
        {
            return latestRecords;
        }

        await using var connection = new SqliteConnection(_connectionString);
        await connection.OpenAsync(cancellationToken);
        await EnsureSchemaAsync(connection, cancellationToken);

        foreach (var pathBatch in sourceRelativePaths.Distinct(StringComparer.OrdinalIgnoreCase).Chunk(400))
        {
            await using var command = connection.CreateCommand();
            var parameters = new List<string>(pathBatch.Length);
            for (var index = 0; index < pathBatch.Length; index++)
            {
                var parameterName = $"$path{index}";
                parameters.Add($"({parameterName})");
                command.Parameters.AddWithValue(parameterName, pathBatch[index]);
            }

            command.CommandText = $"""
                WITH Requested(SourceRelativePath) AS (VALUES {string.Join(", ", parameters)}),
                Latest AS (
                    SELECT SourceRelativePath, MAX(Id) AS Id
                    FROM BackupRecords
                    WHERE SourceRelativePath IN (SELECT SourceRelativePath FROM Requested)
                    GROUP BY SourceRelativePath
                )
                SELECT record.Id, record.FileName, record.SourceRelativePath, record.SourceSize,
                       record.DestinationPath, record.DestinationSize, record.SourceSha256,
                       record.DestinationSha256, record.Status, record.ErrorDetails, record.RecordedAt,
                       record.DestinationFolder
                FROM BackupRecords AS record
                INNER JOIN Latest ON record.Id = Latest.Id;
                """;

            await using var reader = await command.ExecuteReaderAsync(cancellationToken);
            while (await reader.ReadAsync(cancellationToken))
            {
                var record = ReadRecord(reader);
                latestRecords[record.SourceRelativePath] = record;
            }
        }

        return latestRecords;
    }

    private static BackupRecord ReadRecord(SqliteDataReader reader) => new(
        reader.GetInt64(0),
        reader.GetString(1),
        reader.GetString(2),
        reader.GetInt64(3),
        reader.IsDBNull(4) ? null : reader.GetString(4),
        reader.IsDBNull(5) ? null : reader.GetInt64(5),
        reader.IsDBNull(6) ? null : reader.GetString(6),
        reader.IsDBNull(7) ? null : reader.GetString(7),
        reader.GetString(8),
        reader.IsDBNull(9) ? null : reader.GetString(9),
        DateTimeOffset.Parse(reader.GetString(10), System.Globalization.CultureInfo.InvariantCulture),
        reader.IsDBNull(11) ? null : reader.GetString(11));

    private static async Task EnsureSchemaAsync(SqliteConnection connection, CancellationToken cancellationToken)
    {
        await using var command = connection.CreateCommand();
        command.CommandText = """
            CREATE TABLE IF NOT EXISTS BackupRecords (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                FileName TEXT NOT NULL,
                SourceRelativePath TEXT NOT NULL,
                SourceSize INTEGER NOT NULL,
                DestinationPath TEXT NULL,
                DestinationFolder TEXT NULL,
                DestinationSize INTEGER NULL,
                SourceSha256 TEXT NULL,
                DestinationSha256 TEXT NULL,
                Status TEXT NOT NULL,
                ErrorDetails TEXT NULL,
                RecordedAt TEXT NOT NULL
            );
            CREATE INDEX IF NOT EXISTS IX_BackupRecords_RecordedAt ON BackupRecords (RecordedAt DESC);
            """;
        await command.ExecuteNonQueryAsync(cancellationToken);

        await using var columnsCommand = connection.CreateCommand();
        columnsCommand.CommandText = "PRAGMA table_info(BackupRecords);";
        await using var reader = await columnsCommand.ExecuteReaderAsync(cancellationToken);
        var hasDestinationFolder = false;
        while (await reader.ReadAsync(cancellationToken))
        {
            if (string.Equals(reader.GetString(1), "DestinationFolder", StringComparison.OrdinalIgnoreCase))
            {
                hasDestinationFolder = true;
                break;
            }
        }

        await reader.DisposeAsync();
        if (!hasDestinationFolder)
        {
            await using var migrationCommand = connection.CreateCommand();
            migrationCommand.CommandText = "ALTER TABLE BackupRecords ADD COLUMN DestinationFolder TEXT NULL;";
            await migrationCommand.ExecuteNonQueryAsync(cancellationToken);
        }
    }

    private static void AddNullable(SqliteCommand command, string name, object? value)
    {
        command.Parameters.AddWithValue(name, value ?? DBNull.Value);
    }
}
