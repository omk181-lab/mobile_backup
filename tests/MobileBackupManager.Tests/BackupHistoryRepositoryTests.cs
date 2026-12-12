using Microsoft.Data.Sqlite;
using MobileBackupManager.Data.Repositories;
using MobileBackupManager.Models;
using MobileBackupManager.Services;
using MobileBackupManager.ViewModels;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class BackupHistoryRepositoryTests
{
    [Fact]
    public async Task RecordsPersistWhenRepositoryIsReopened()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-history-{Guid.NewGuid():N}");
        var databasePath = Path.Combine(root, "history.db");
        try
        {
            var timestamp = DateTimeOffset.UtcNow;
            var firstRepository = new BackupHistoryRepository(databasePath);
            await firstRepository.AddAsync(new BackupRecord(
                0,
                "Sample.png",
                "DCIM/Camera/Sample.png",
                12,
                Path.Combine(root, "Backup", "Sample.png"),
                12,
                "SOURCEHASH",
                "DESTHASH",
                "VERIFIED",
                null,
                timestamp));

            var reopenedRepository = new BackupHistoryRepository(databasePath);
            var records = await reopenedRepository.GetRecentAsync();

            var record = Assert.Single(records);
            Assert.Equal("Sample.png", record.FileName);
            Assert.Equal("DCIM/Camera/Sample.png", record.SourceRelativePath);
            Assert.Equal(12, record.SourceSize);
            Assert.Equal(12, record.DestinationSize);
            Assert.Equal("VERIFIED", record.Status);
            Assert.Equal("SOURCEHASH", record.SourceSha256);
            Assert.Equal("DESTHASH", record.DestinationSha256);
            Assert.Equal(timestamp, record.RecordedAt);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task FailedRecordKeepsVerificationFieldsEmpty()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-history-{Guid.NewGuid():N}");
        var databasePath = Path.Combine(root, "history.db");
        try
        {
            var repository = new BackupHistoryRepository(databasePath);
            await repository.AddAsync(new BackupRecord(
                0,
                "Unreadable.bin",
                "Download/Unreadable.bin",
                99,
                null,
                null,
                null,
                null,
                "FAILED",
                "Access denied",
                DateTimeOffset.UtcNow));

            var record = Assert.Single(await repository.GetRecentAsync());

            Assert.Equal("FAILED", record.Status);
            Assert.Null(record.DestinationPath);
            Assert.Null(record.SourceSha256);
            Assert.Null(record.DestinationSha256);
            Assert.Equal("Access denied", record.ErrorDetails);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task HistoryViewModelLoadsRecentRecordsAndSummary()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-history-{Guid.NewGuid():N}");
        var databasePath = Path.Combine(root, "history.db");
        try
        {
            var repository = new BackupHistoryRepository(databasePath);
            await repository.AddAsync(new BackupRecord(0, "One.jpg", "Camera/One.jpg", 1, "Backup/One.jpg", 1, "A", "A", "VERIFIED", null, DateTimeOffset.UtcNow));
            await repository.AddAsync(new BackupRecord(0, "Two.jpg", "Camera/Two.jpg", 1, null, null, null, null, "FAILED", "read error", DateTimeOffset.UtcNow));
            var viewModel = new BackupHistoryViewModel(
                new BackupHistoryRepository(databasePath),
                new LocalDemoCopyService(Path.Combine(root, "MobileStorage"), Path.Combine(root, "BackupDestination")));

            await viewModel.RefreshCommand.ExecuteAsync(null);

            Assert.Equal(2, viewModel.Records.Count);
            Assert.Equal("2 records • 1 verified • 1 failed", viewModel.Summary);
            Assert.Null(viewModel.LoadError);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public async Task ExistingHistoryDatabaseMigratesWithoutLosingRecords()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-history-migration-{Guid.NewGuid():N}");
        var databasePath = Path.Combine(root, "history.db");
        Directory.CreateDirectory(root);
        try
        {
            await using (var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = databasePath }.ToString()))
            {
                await connection.OpenAsync();
                await using var command = connection.CreateCommand();
                command.CommandText = """
                    CREATE TABLE BackupRecords (
                        Id INTEGER PRIMARY KEY AUTOINCREMENT,
                        FileName TEXT NOT NULL,
                        SourceRelativePath TEXT NOT NULL,
                        SourceSize INTEGER NOT NULL,
                        DestinationPath TEXT NULL,
                        DestinationSize INTEGER NULL,
                        SourceSha256 TEXT NULL,
                        DestinationSha256 TEXT NULL,
                        Status TEXT NOT NULL,
                        ErrorDetails TEXT NULL,
                        RecordedAt TEXT NOT NULL
                    );
                    INSERT INTO BackupRecords (FileName, SourceRelativePath, SourceSize, Status, RecordedAt)
                    VALUES ('Old.png', 'Camera/Old.png', 10, 'FAILED', '2026-11-25T00:00:00.0000000+00:00');
                    """;
                await command.ExecuteNonQueryAsync();
            }

            var repository = new BackupHistoryRepository(databasePath);
            var record = Assert.Single(await repository.GetRecentAsync());

            Assert.Equal("Old.png", record.FileName);
            Assert.Null(record.DestinationFolder);
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            Directory.Delete(root, recursive: true);
        }
    }
}
