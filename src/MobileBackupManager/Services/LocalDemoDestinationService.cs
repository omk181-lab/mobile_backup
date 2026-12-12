using System.IO;
using MobileBackupManager.Models;

namespace MobileBackupManager.Services;

public sealed class LocalDemoDestinationService
{
    private static readonly string[] InitialFolders =
    [
        "Photos/Birthday",
        "Photos/Family",
        "Photos/Travel",
        "Videos",
        "Documents"
    ];

    private readonly string _destinationRoot;

    public LocalDemoDestinationService(string destinationRoot)
    {
        _destinationRoot = Path.GetFullPath(destinationRoot);
    }

    public string DestinationRoot => _destinationRoot;

    public void EnsureDemoStructure()
    {
        if (Directory.Exists(_destinationRoot))
        {
            return;
        }

        Directory.CreateDirectory(_destinationRoot);
        foreach (var relativePath in InitialFolders)
        {
            Directory.CreateDirectory(ResolveChildPath(relativePath));
        }
    }

    public FolderNode GetFolderTree()
    {
        Directory.CreateDirectory(_destinationRoot);
        var root = new FolderNode { Name = Path.GetFileName(_destinationRoot), RelativePath = string.Empty };
        AddChildren(root, _destinationRoot);
        return root;
    }

    public bool TryDeleteEmptyFolder(string relativePath, out string error)
    {
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            error = "The destination root cannot be deleted.";
            return false;
        }

        string folderPath;
        try
        {
            folderPath = ResolveChildPath(relativePath);
        }
        catch (InvalidOperationException exception)
        {
            error = exception.Message;
            return false;
        }

        if (!Directory.Exists(folderPath))
        {
            error = "The selected destination folder no longer exists.";
            return false;
        }

        try
        {
            Directory.Delete(folderPath, recursive: false);
            return true;
        }
        catch (IOException)
        {
            error = "Only empty destination folders can be deleted. Remove or back up their contents first.";
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            error = "Windows denied access to the selected destination folder.";
            return false;
        }
    }

    public bool TryCreateFolder(string parentRelativePath, string folderName, out string createdRelativePath, out string error)
    {
        createdRelativePath = string.Empty;
        error = string.Empty;
        if (string.IsNullOrWhiteSpace(folderName) || folderName != folderName.Trim() || folderName is "." or ".." ||
            folderName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            error = "Enter a valid folder name without path separators or leading/trailing spaces.";
            return false;
        }

        string parentPath;
        try
        {
            parentPath = string.IsNullOrEmpty(parentRelativePath) ? _destinationRoot : ResolveChildPath(parentRelativePath);
        }
        catch (InvalidOperationException exception)
        {
            error = exception.Message;
            return false;
        }

        if (!Directory.Exists(parentPath))
        {
            error = "The selected parent destination folder no longer exists.";
            return false;
        }

        var newFolderPath = Path.GetFullPath(Path.Combine(parentPath, folderName));
        var rootPrefix = Path.TrimEndingDirectorySeparator(_destinationRoot) + Path.DirectorySeparatorChar;
        if (!newFolderPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            error = "The new folder must remain inside the demo destination.";
            return false;
        }

        if (Directory.Exists(newFolderPath) || File.Exists(newFolderPath))
        {
            error = "A file or folder with that name already exists here.";
            return false;
        }

        try
        {
            Directory.CreateDirectory(newFolderPath);
            createdRelativePath = Path.GetRelativePath(_destinationRoot, newFolderPath).Replace(Path.DirectorySeparatorChar, '/');
            return true;
        }
        catch (IOException)
        {
            error = "Windows could not create the destination folder.";
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            error = "Windows denied access to the demo destination.";
            return false;
        }
    }

    private string ResolveChildPath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_destinationRoot, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        var rootPath = Path.TrimEndingDirectorySeparator(_destinationRoot);
        var rootPrefix = rootPath + Path.DirectorySeparatorChar;
        if (!fullPath.StartsWith(rootPrefix, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("The selected path is outside the demo destination.");
        }

        return fullPath;
    }

    private static void AddChildren(FolderNode parent, string parentPath)
    {
        foreach (var path in Directory.EnumerateDirectories(parentPath).OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var folderName = Path.GetFileName(path);
            var relativePath = parent.RelativePath.Length == 0 ? folderName : $"{parent.RelativePath}/{folderName}";
            var node = new FolderNode
            {
                Name = folderName,
                RelativePath = relativePath
            };
            parent.Children.Add(node);
            AddChildren(node, path);
        }
    }
}