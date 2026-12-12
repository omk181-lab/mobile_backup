using System.Security.Cryptography;
using MobileBackupManager.Services;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class LocalDemoCopyServiceTests
{
    [Fact]
    public async Task CopyVerifiesDestinationAndLeavesSourceUnchanged()
    {
        var root = CreateTemporaryRoot();
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        var sourcePath = Path.Combine(sourceRoot, "DCIM", "Camera", "Sample.jpg");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        Directory.CreateDirectory(destinationRoot);
        var sourceBytes = RandomNumberGenerator.GetBytes(256 * 1024);
        await File.WriteAllBytesAsync(sourcePath, sourceBytes);
        var sourceHashBefore = SHA256.HashData(sourceBytes);
        var sourceTimestampBefore = File.GetLastWriteTimeUtc(sourcePath);

        try
        {
            var service = new LocalDemoCopyService(sourceRoot, destinationRoot);
            var result = await service.CopyAndVerifyAsync("DCIM/Camera/Sample.jpg", string.Empty);
            var destinationBytes = await File.ReadAllBytesAsync(result.DestinationPath);

            Assert.Equal(sourceBytes, destinationBytes);
            Assert.Equal(sourceBytes.LongLength, result.Size);
            Assert.Equal(Convert.ToHexString(sourceHashBefore), result.Sha256);
            Assert.Equal(sourceHashBefore, SHA256.HashData(destinationBytes));
            Assert.Equal(sourceBytes, await File.ReadAllBytesAsync(sourcePath));
            Assert.Equal(sourceTimestampBefore, File.GetLastWriteTimeUtc(sourcePath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CopyUsesNumberedNameInsteadOfOverwritingExistingDestination()
    {
        var root = CreateTemporaryRoot();
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        var sourcePath = Path.Combine(sourceRoot, "Photos", "Same.png");
        Directory.CreateDirectory(Path.GetDirectoryName(sourcePath)!);
        Directory.CreateDirectory(destinationRoot);
        await File.WriteAllTextAsync(sourcePath, "new source content");
        var originalDestination = Path.Combine(destinationRoot, "Same.png");
        await File.WriteAllTextAsync(originalDestination, "existing destination content");

        try
        {
            var service = new LocalDemoCopyService(sourceRoot, destinationRoot);
            var result = await service.CopyAndVerifyAsync("Photos/Same.png", string.Empty);

            Assert.Equal(Path.Combine(destinationRoot, "Same_1.png"), result.DestinationPath);
            Assert.Equal("existing destination content", await File.ReadAllTextAsync(originalDestination));
            Assert.Equal("new source content", await File.ReadAllTextAsync(result.DestinationPath));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task CopyRejectsPathsOutsideConfiguredRoots()
    {
        var root = CreateTemporaryRoot();
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        Directory.CreateDirectory(sourceRoot);
        Directory.CreateDirectory(destinationRoot);
        try
        {
            var service = new LocalDemoCopyService(sourceRoot, destinationRoot);

            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CopyAndVerifyAsync("../outside.txt", string.Empty));
            await Assert.ThrowsAsync<InvalidOperationException>(() => service.CopyAndVerifyAsync("inside.txt", "../outside"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public async Task ConflictCountReportsExistingDestinationNames()
    {
        var root = CreateTemporaryRoot();
        var sourceRoot = Path.Combine(root, "MobileStorage");
        var destinationRoot = Path.Combine(root, "BackupDestination");
        Directory.CreateDirectory(Path.Combine(sourceRoot, "Camera"));
        Directory.CreateDirectory(destinationRoot);
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "Camera", "Existing.jpg"), "source");
        await File.WriteAllTextAsync(Path.Combine(sourceRoot, "Camera", "New.jpg"), "source");
        await File.WriteAllTextAsync(Path.Combine(destinationRoot, "Existing.jpg"), "destination");

        try
        {
            var service = new LocalDemoCopyService(sourceRoot, destinationRoot);
            var conflicts = service.CountExistingFileNameConflicts(
                ["Camera/Existing.jpg", "Camera/New.jpg"],
                string.Empty);

            Assert.Equal(1, conflicts);
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryRoot()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-copy-{Guid.NewGuid():N}");
        Directory.CreateDirectory(root);
        return root;
    }
}
