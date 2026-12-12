using MobileBackupManager.Providers;
using Xunit;

namespace MobileBackupManager.Tests;

public sealed class LocalDemoSourceProviderTests
{
    [Fact]
    public void DemoLibraryCreatesSyntheticImagesAndListsThemInCameraFolder()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-demo-{Guid.NewGuid():N}");
        try
        {
            var provider = new LocalDemoSourceProvider(root);
            provider.EnsureDemoLibrary();

            var photos = provider.GetFiles("DCIM/Camera", "Photos");

            Assert.Equal(2, photos.Count);
            Assert.All(photos, photo => Assert.Equal(".PNG", photo.Extension));
            Assert.All(photos, photo => Assert.NotNull(photo.Thumbnail));
            Assert.All(photos, photo => Assert.NotNull(photo.Preview));
            Assert.True(File.Exists(Path.Combine(root, "Documents", "Demo_Notes.txt")));
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }

    [Fact]
    public void VideoEntryUsesFullOriginalPathWithoutImagePreview()
    {
        var root = Path.Combine(Path.GetTempPath(), $"mobile-backup-video-{Guid.NewGuid():N}");
        try
        {
            var provider = new LocalDemoSourceProvider(root);
            provider.EnsureDemoLibrary();
            var videoPath = Path.Combine(root, "Movies", "Full_Length.mp4");
            File.WriteAllBytes(videoPath, [0, 1, 2, 3]);

            var video = Assert.Single(provider.GetFiles("Movies", "Videos"));

            Assert.True(video.IsVideo);
            Assert.Equal(Path.GetFullPath(videoPath), video.FullPath);
            Assert.Null(video.Thumbnail);
            Assert.Null(video.Preview);
        }
        finally
        {
            if (Directory.Exists(root))
            {
                Directory.Delete(root, recursive: true);
            }
        }
    }
}
