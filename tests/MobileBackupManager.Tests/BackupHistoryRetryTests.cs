using Microsoft.Data.Sqlite;
using MobileBackupManager.Data.Repositories;
using MobileBackupManager.Models;
using MobileBackupManager.Services;
using MobileBackupManager.ViewModels;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class BackupHistoryRetryTests
{
    [Fact]
    public async Task FailedRecordCanBeRetriedAndCreatesVerifiedHistoryEntry()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-retry-{Guid.NewGuid():N}");
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        var sourcePath = Path.Combine(sourceRoot, "DCIM", "Camera", "Retry.png");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        Directory.CreateDirectory(Path.Combine(destinationRoot, "Photos", "Family"));
        await File.WriteAllBytesAsync(sourcePath, [1, 2, 3, 4, 5]);
        var databasePath = Path.Combine(root, "history.db");
        try
        {
            var repository = new BackupHistoryRepository(databasePath);
            await repository.AddAsync(new BackupRecord(
                0,
                "Retry.png",
                "DCIM/Camera/Retry.png",
                5,
                null,
                null,
                null,
                null,
                "FAILED",
                "previous attempt failed",
                DateTimeOffset.UtcNow,
                "Photos/Family"));
            var viewModel = new BackupHistoryViewModel(
                repository,
                new LocalDemoCopyService(sourceRoot, destinationRoot));
            await viewModel.RefreshCommand.ExecuteAsync(null);
            viewModel.SelectedRecord = viewModel.Records[0];

            Assert.True(viewModel.CanRetrySelectedRecord);
            await viewModel.RetrySelectedCommand.ExecuteAsync(null);

            var records = await repository.GetRecentAsync();
            Assert.Equal(2, records.Count);
            Assert.Equal("VERIFIED", records[0].Status);
            Assert.Equal("Photos/Family", records[0].DestinationFolder);
            Assert.Equal("FAILED", records[1].Status);
            Assert.True(File.Exists(records[0].DestinationPath));
            Assert.Equal("2 records • 1 verified • 1 failed", viewModel.Summary);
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
    public async Task FailedLegacyRecordWithoutDestinationCannotBeRetried()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-retry-{Guid.NewGuid():N}");
        var databasePath = Path.Combine(root, "history.db");
        try
        {
            var repository = new BackupHistoryRepository(databasePath);
            await repository.AddAsync(new BackupRecord(
                0,
                "Legacy.png",
                "DCIM/Camera/Legacy.png",
                1,
                null,
                null,
                null,
                null,
                "FAILED",
                "old failure",
                DateTimeOffset.UtcNow));
            var viewModel = new BackupHistoryViewModel(
                repository,
                new LocalDemoCopyService(Path.Combine(root, "MobileStorage"), Path.Combine(root, "BackupDestination")));
            await viewModel.RefreshCommand.ExecuteAsync(null);
            viewModel.SelectedRecord = viewModel.Records[0];

            Assert.False(viewModel.CanRetrySelectedRecord);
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
}
