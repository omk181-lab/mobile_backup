using System.Collections.ObjectModel;

namespace MobileBackupManager.Models;

public sealed class FolderNode
{
    public required string Name { get; init; }
    public required string RelativePath { get; init; }
    public ObservableCollection<FolderNode> Children { get; } = [];
}