using MobileBackupManager.Services;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class LocalDemoDestinationServiceTests
{
    [Fact]
    public void DeleteEmptyDestinationFolderRemovesOnlySelectedFolder()
    {
        var root = CreateTemporaryRoot();
        try
        {
            var service = new LocalDemoDestinationService(root);
            service.EnsureDemoStructure();

            var deleted = service.TryDeleteEmptyFolder("Photos/Family", out var error);

            Assert.True(deleted, error);
            Assert.False(Directory.Exists(Path.Combine(root, "Photos", "Family")));
            Assert.True(Directory.Exists(Path.Combine(root, "Photos", "Birthday")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void NonEmptyDestinationFolderIsNotDeleted()
    {
        var root = CreateTemporaryRoot();
        try
        {
            var service = new LocalDemoDestinationService(root);
            service.EnsureDemoStructure();
            File.WriteAllText(Path.Combine(root, "Photos", "Family", "keep.txt"), "demo backup");

            var deleted = service.TryDeleteEmptyFolder("Photos/Family", out var error);

            Assert.False(deleted);
            Assert.Contains("empty", error, StringComparison.OrdinalIgnoreCase);
            Assert.True(File.Exists(Path.Combine(root, "Photos", "Family", "keep.txt")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void DestinationRootAndOutsidePathsCannotBeDeleted()
    {
        var root = CreateTemporaryRoot();
        try
        {
            var service = new LocalDemoDestinationService(root);
            service.EnsureDemoStructure();

            Assert.False(service.TryDeleteEmptyFolder(string.Empty, out _));
            Assert.False(service.TryDeleteEmptyFolder("../outside", out _));
            Assert.True(Directory.Exists(root));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CreateFolderAddsChildUnderSelectedDestinationFolder()
    {
        var root = CreateTemporaryRoot();
        try
        {
            var service = new LocalDemoDestinationService(root);
            service.EnsureDemoStructure();

            var created = service.TryCreateFolder("Photos", "Weekend Trips", out var relativePath, out var error);

            Assert.True(created, error);
            Assert.Equal("Photos/Weekend Trips", relativePath);
            Assert.True(Directory.Exists(Path.Combine(root, "Photos", "Weekend Trips")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Fact]
    public void CreateFolderRejectsDuplicateAndPathLikeNames()
    {
        var root = CreateTemporaryRoot();
        try
        {
            var service = new LocalDemoDestinationService(root);
            service.EnsureDemoStructure();

            Assert.False(service.TryCreateFolder("Photos", "Birthday", out _, out _));
            Assert.False(service.TryCreateFolder("Photos", "../outside", out _, out _));
            Assert.False(Directory.Exists(Path.Combine(root, "outside")));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    private static string CreateTemporaryRoot()
    {
        return Path.Combine(Path.GetTempPath(), $"mobile-backup-destination-{Guid.NewGuid():N}");
    }
}
