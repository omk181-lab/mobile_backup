using Microsoft.Data.Sqlite;
using MobileBackupManager.Data.Repositories;
using MobileBackupManager.Providers;
using MobileBackupManager.Services;
using MobileBackupManager.ViewModels;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class OrganizerBulkCopyTests
{
    [Fact]
    public async Task SelectedDemoFilesAreCopiedAndVerifiedAsBatch()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-batch-{Guid.NewGuid():N}");
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        try
        {
            var viewModel = new OrganizerViewModel(
                new LocalDemoSourceProvider(sourceRoot),
                new LocalDemoDestinationService(destinationRoot),
                new LocalDemoCopyService(sourceRoot, destinationRoot),
                new BackupHistoryRepository(Path.Combine(root, "history.db")));
            await viewModel.RefreshSourceCommand.ExecuteAsync(null);
            var selectedFiles = viewModel.Files.ToArray();
            viewModel.UpdateFileSelection(selectedFiles);

            Assert.Equal(2, viewModel.SelectedFileCount);
            Assert.True(viewModel.CanCopySelectedFiles);

            await viewModel.CopyFilesAsync(selectedFiles);

            Assert.All(selectedFiles, file => Assert.Equal("VERIFIED", file.BackupStatus));
            Assert.Equal(2, Directory.EnumerateFiles(destinationRoot, "*.png", SearchOption.AllDirectories).Count());
            Assert.Contains("2 verified", viewModel.OperationMessage, StringComparison.Ordinal);
            var history = await new BackupHistoryRepository(Path.Combine(root, "history.db")).GetRecentAsync();
            Assert.Equal(2, history.Count);
            Assert.All(history, record => Assert.Equal("VERIFIED", record.Status));

            var sourceRootNode = viewModel.SourceFolders.Single();
            var documentsFolder = sourceRootNode.Children.Single(folder => folder.Name == "Documents");
            var cameraFolder = sourceRootNode.Children.Single(folder => folder.Name == "DCIM").Children.Single(folder => folder.Name == "Camera");
            await viewModel.SelectFolderAsync(documentsFolder);
            await viewModel.SelectFolderAsync(cameraFolder);

            Assert.All(viewModel.Files, file => Assert.Equal("VERIFIED", file.BackupStatus));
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