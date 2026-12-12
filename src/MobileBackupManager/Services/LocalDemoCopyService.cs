using System.Buffers;
using System.IO;
using System.Security.Cryptography;

namespace MobileBackupManager.Services;

public sealed record CopyVerificationResult(string DestinationPath, long Size, string Sha256);

public sealed class LocalDemoCopyService
{
    private readonly string _sourceRoot;
    private readonly string _destinationRoot;

    public LocalDemoCopyService(string sourceRoot, string destinationRoot)
    {
        _sourceRoot = Path.GetFullPath(sourceRoot);
        _destinationRoot = Path.GetFullPath(destinationRoot);
    }

    public int CountExistingFileNameConflicts(IEnumerable<string> sourceRelativePaths, string destinationRelativeFolder)
    {
        var destinationFolder = string.IsNullOrEmpty(destinationRelativeFolder)
            ? _destinationRoot
            : ResolveContainedPath(_destinationRoot, destinationRelativeFolder);
        if (!Directory.Exists(destinationFolder))
        {
            throw new DirectoryNotFoundException("The selected demo destination folder no longer exists.");
        }

        return sourceRelativePaths
            .Select(path => Path.GetFileName(ResolveContainedPath(_sourceRoot, path)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Count(fileName => File.Exists(Path.Combine(destinationFolder, fileName)) || Directory.Exists(Path.Combine(destinationFolder, fileName)));
    }

    public async Task<CopyVerificationResult> CopyAndVerifyAsync(
        string sourceRelativePath,
        string destinationRelativeFolder,
        CancellationToken cancellationToken = default)
    {
        var sourcePath = ResolveContainedPath(_sourceRoot, sourceRelativePath);
        var destinationFolder = string.IsNullOrEmpty(destinationRelativeFolder)
            ? _destinationRoot
            : ResolveContainedPath(_destinationRoot, destinationRelativeFolder);

        if (!File.Exists(sourcePath))
        {
            throw new FileNotFoundException("The selected demo source file no longer exists.", sourcePath);
        }

        if (!Directory.Exists(destinationFolder))
        {
            throw new DirectoryNotFoundException("The selected demo destination folder no longer exists.");
        }

        var originalLength = new FileInfo(sourcePath).Length;
        var tempPath = Path.Combine(destinationFolder, $".{Guid.NewGuid():N}.partial");
        var destinationPath = GetAvailableDestinationPath(destinationFolder, Path.GetFileName(sourcePath));

        try
        {
            using var sourceHash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = ArrayPool<byte>.Shared.Rent(128 * 1024);
            long copiedLength = 0;
            try
            {
                await using var source = new FileStream(sourcePath, FileMode.Open, FileAccess.Read, FileShare.Read, buffer.Length, FileOptions.Asynchronous | FileOptions.SequentialScan);
                await using (var destination = new FileStream(tempPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, buffer.Length, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    int bytesRead;
                    while ((bytesRead = await source.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken)) > 0)
                    {
                        cancellationToken.ThrowIfCancellationRequested();
                        sourceHash.AppendData(buffer, 0, bytesRead);
                        await destination.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                        copiedLength += bytesRead;
                    }

                    await destination.FlushAsync(cancellationToken);
                }

                if (copiedLength != originalLength)
                {
                    throw new IOException("The source file changed size while it was being copied.");
                }
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(buffer);
            }

            var sourceSha256 = sourceHash.GetHashAndReset();
            await using (var verificationStream = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var destinationHash = await SHA256.HashDataAsync(verificationStream, cancellationToken);
                if (verificationStream.Length != originalLength ||
                    !CryptographicOperations.FixedTimeEquals(sourceSha256, destinationHash))
                {
                    throw new IOException("The copied file did not pass size and SHA-256 verification.");
                }
            }

            FileStream publishedFile;
            while (true)
            {
                cancellationToken.ThrowIfCancellationRequested();
                try
                {
                    publishedFile = new FileStream(destinationPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                    break;
                }
                catch (IOException) when (File.Exists(destinationPath))
                {
                    destinationPath = GetAvailableDestinationPath(destinationFolder, Path.GetFileName(sourcePath));
                }
            }

            try
            {
                await using (publishedFile)
                await using (var verifiedTemp = new FileStream(tempPath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan))
                {
                    await verifiedTemp.CopyToAsync(publishedFile, 128 * 1024, cancellationToken);
                    await publishedFile.FlushAsync(cancellationToken);
                }

                await using var finalVerificationStream = new FileStream(destinationPath, FileMode.Open, FileAccess.Read, FileShare.Read, 128 * 1024, FileOptions.Asynchronous | FileOptions.SequentialScan);
                var finalHash = await SHA256.HashDataAsync(finalVerificationStream, cancellationToken);
                if (finalVerificationStream.Length != originalLength ||
                    !CryptographicOperations.FixedTimeEquals(sourceSha256, finalHash))
                {
                    throw new IOException("The published destination file did not pass size and SHA-256 verification.");
                }

                return new CopyVerificationResult(destinationPath, originalLength, Convert.ToHexString(finalHash));
            }
            catch
            {
                TryDeletePartial(destinationPath);
                throw;
            }
        }
        finally
        {
            try
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }
    }

    private static string ResolveContainedPath(string root, string relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            throw new InvalidOperationException("A relative path is required.");
        }

        var fullPath = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootPrefix = Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The selected path is outside the configured demo folder.");
        }

        return fullPath;
    }

    private static string GetAvailableDestinationPath(string destinationFolder, string fileName)
    {
        var extension = Path.GetExtension(fileName);
        var name = Path.GetFileNameWithoutExtension(fileName);
        var candidate = Path.Combine(destinationFolder, fileName);
        var suffix = 1;
        while (File.Exists(candidate) || Directory.Exists(candidate))
        {
            candidate = Path.Combine(destinationFolder, $"{name}_{suffix}{extension}");
            suffix++;
        }

        return candidate;
    }

    private static void TryDeletePartial(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
