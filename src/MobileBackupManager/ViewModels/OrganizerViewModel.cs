using System.Collections.ObjectModel;
using System.IO;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MobileBackupManager.Models;
using MobileBackupManager.Data.Repositories;
using MobileBackupManager.Providers;
using MobileBackupManager.Services;

namespace MobileBackupManager.ViewModels;

public partial class OrganizerViewModel : ObservableObject
{
    private readonly LocalDemoSourceProvider _sourceProvider;
    private readonly LocalDemoDestinationService _destinationService;
    private readonly LocalDemoCopyService _copyService;
    private readonly BackupHistoryRepository _historyRepository;
    private string _selectedFolderPath = "DCIM/Camera";
    private DemoFileEntry[] _selectedFiles = [];
    private int _fileLoadGeneration;

    public OrganizerViewModel(
        LocalDemoSourceProvider sourceProvider,
        LocalDemoDestinationService destinationService,
        LocalDemoCopyService copyService,
        BackupHistoryRepository historyRepository)
    {
        _sourceProvider = sourceProvider;
        _destinationService = destinationService;
        _copyService = copyService;
        _historyRepository = historyRepository;
        _destinationService.EnsureDemoStructure();
    }

    public ObservableCollection<FolderNode> SourceFolders { get; } = [];
    public ObservableCollection<FolderNode> DestinationFolders { get; } = [];
    public ObservableCollection<DemoFileEntry> Files { get; } = [];
    public IReadOnlyList<string> FileFilters { get; } = ["All file types", "Photos", "Videos", "Documents"];
    public IReadOnlyList<DemoFileEntry> SelectedFiles => _selectedFiles;
    public int SelectedFileCount => _selectedFiles.Length;
    public long SelectedTotalSize => _selectedFiles.Sum(file => file.Size);
    public string SelectionSummary => _selectedFiles.Length == 0
        ? "No files selected"
        : $"{_selectedFiles.Length} selected • {FormatSize(SelectedTotalSize)}";

    public bool CanDeleteSelectedDestinationFolder => SelectedDestinationFolder is { RelativePath.Length: > 0 };
    public bool CanCreateSelectedDestinationFolder => SelectedDestinationFolder is not null;
    public bool CanCopySelectedFile => SelectedFile is not null && SelectedDestinationFolder is not null && !IsCopying;
    public bool CanCopySelectedFiles => SelectedFileCount > 1 && SelectedDestinationFolder is not null && !IsCopying;

    [ObservableProperty]
    private string currentFolderName = "Camera";

    [ObservableProperty]
    private string selectedFilter = "All file types";

    [ObservableProperty]
    private string fileSummary = "Preparing synthetic sample library...";

    [ObservableProperty]
    private DemoFileEntry? selectedFile;

    [ObservableProperty]
    private FolderNode? selectedDestinationFolder;

    [ObservableProperty]
    private bool isCopying;

    [ObservableProperty]
    private string operationMessage = "Select a file and destination folder to copy.";

    [RelayCommand]
    private async Task RefreshSourceAsync(CancellationToken cancellationToken)
    {
        _sourceProvider.EnsureDemoLibrary();
        SourceFolders.Clear();
        var root = _sourceProvider.GetFolderTree();
        SourceFolders.Add(root);
        var cameraFolder = FindFolder(root, "DCIM/Camera") ?? root;
        await SelectFolderAsync(cameraFolder, cancellationToken);
        RefreshDestination();
    }

    public void RefreshDestination()
    {
        DestinationFolders.Clear();
        DestinationFolders.Add(_destinationService.GetFolderTree());
        SelectedDestinationFolder = DestinationFolders[0];
    }

    public bool CreateSelectedDestinationFolder(string folderName, out string error)
    {
        error = string.Empty;
        if (SelectedDestinationFolder is not { } parentFolder)
        {
            error = "Select a destination folder first.";
            return false;
        }

        if (!_destinationService.TryCreateFolder(parentFolder.RelativePath, folderName, out var createdPath, out error))
        {
            return false;
        }

        DestinationFolders.Clear();
        var root = _destinationService.GetFolderTree();
        DestinationFolders.Add(root);
        SelectedDestinationFolder = FindFolder(root, createdPath) ?? root;
        return true;
    }

    public bool DeleteSelectedDestinationFolder(out string error)
    {
        error = string.Empty;
        if (SelectedDestinationFolder is not { RelativePath.Length: > 0 } selectedFolder)
        {
            error = "Select a destination subfolder first.";
            return false;
        }

        var parentPath = selectedFolder.RelativePath.Contains('/')
            ? selectedFolder.RelativePath[..selectedFolder.RelativePath.LastIndexOf('/')]
            : string.Empty;
        if (!_destinationService.TryDeleteEmptyFolder(selectedFolder.RelativePath, out error))
        {
            return false;
        }

        DestinationFolders.Clear();
        var root = _destinationService.GetFolderTree();
        DestinationFolders.Add(root);
        SelectedDestinationFolder = FindFolder(root, parentPath) ?? root;
        return true;
    }

    partial void OnSelectedDestinationFolderChanged(FolderNode? value)
    {
        OnPropertyChanged(nameof(CanDeleteSelectedDestinationFolder));
        OnPropertyChanged(nameof(CanCreateSelectedDestinationFolder));
        OnPropertyChanged(nameof(CanCopySelectedFile));
        OnPropertyChanged(nameof(CanCopySelectedFiles));
        CopySelectedFileCommand.NotifyCanExecuteChanged();
    }

    partial void OnSelectedFileChanged(DemoFileEntry? value)
    {
        OnPropertyChanged(nameof(CanCopySelectedFile));
        CopySelectedFileCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsCopyingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanCopySelectedFile));
        OnPropertyChanged(nameof(CanCopySelectedFiles));
        CopySelectedFileCommand.NotifyCanExecuteChanged();
    }

    public void UpdateFileSelection(IEnumerable<DemoFileEntry> selectedFiles)
    {
        _selectedFiles = selectedFiles.Distinct().ToArray();
        OnPropertyChanged(nameof(SelectedFiles));
        OnPropertyChanged(nameof(SelectedFileCount));
        OnPropertyChanged(nameof(SelectedTotalSize));
        OnPropertyChanged(nameof(SelectionSummary));
        OnPropertyChanged(nameof(CanCopySelectedFiles));
    }

    public int GetSelectedFileConflictCount()
    {
        if (SelectedDestinationFolder is not { } destinationFolder)
        {
            return 0;
        }

        return _copyService.CountExistingFileNameConflicts(
            _selectedFiles.Select(file => file.RelativePath),
            destinationFolder.RelativePath);
    }

    [RelayCommand(CanExecute = nameof(CanCopySelectedFile))]
    private async Task CopySelectedFileAsync(CancellationToken cancellationToken)
    {
        if (SelectedFile is not { } file)
        {
            return;
        }

        await CopyFilesAsync([file], cancellationToken);
    }

    public async Task CopyFilesAsync(IReadOnlyList<DemoFileEntry> files, CancellationToken cancellationToken = default)
    {
        if (files.Count == 0 || SelectedDestinationFolder is not { } destinationFolder || IsCopying)
        {
            return;
        }

        IsCopying = true;
        var verifiedCount = 0;
        var failedCount = 0;
        var wasCancelled = false;
        try
        {
            foreach (var file in files)
            {
                cancellationToken.ThrowIfCancellationRequested();
                file.BackupStatus = "COPYING";
                OperationMessage = $"Copying {file.Name}...";
                try
                {
                    var result = await _copyService.CopyAndVerifyAsync(file.RelativePath, destinationFolder.RelativePath, cancellationToken);
                    file.BackupStatus = "VERIFIED";
                    verifiedCount++;
                    await _historyRepository.AddAsync(new BackupRecord(
                        0,
                        file.Name,
                        file.RelativePath,
                        file.Size,
                        result.DestinationPath,
                        result.Size,
                        result.Sha256,
                        result.Sha256,
                        "VERIFIED",
                        null,
                        DateTimeOffset.UtcNow,
                        destinationFolder.RelativePath), cancellationToken);
                    OperationMessage = $"Verified copy: {Path.GetFileName(result.DestinationPath)} • SHA-256 {result.Sha256[..12]} • history saved";
                }
                catch (OperationCanceledException)
                {
                    file.BackupStatus = "PENDING";
                    wasCancelled = true;
                    break;
                }
                catch (Exception exception)
                {
                    file.BackupStatus = "FAILED";
                    failedCount++;
                    OperationMessage = $"Copy failed for {file.Name}: {exception.Message}";
                    try
                    {
                        await _historyRepository.AddAsync(new BackupRecord(
                            0,
                            file.Name,
                            file.RelativePath,
                            file.Size,
                            null,
                            null,
                            null,
                            null,
                            "FAILED",
                            exception.Message,
                            DateTimeOffset.UtcNow,
                            destinationFolder.RelativePath), cancellationToken);
                    }
                    catch (Exception historyException)
                    {
                        OperationMessage += $" History save failed: {historyException.Message}";
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            wasCancelled = true;
        }
        finally
        {
            IsCopying = false;
        }

        OperationMessage = wasCancelled
            ? $"Copy cancelled. {verifiedCount} verified; remaining files are pending. The source was not changed."
            : $"Batch complete: {verifiedCount} verified, {failedCount} failed.";
    }

    public async Task SelectFolderAsync(FolderNode folder, CancellationToken cancellationToken = default)
    {
        _selectedFolderPath = folder.RelativePath;
        CurrentFolderName = folder.Name;
        await LoadFilesAsync(folder.RelativePath, cancellationToken);
    }

    async partial void OnSelectedFilterChanged(string value)
    {
        await LoadFilesAsync(_selectedFolderPath);
    }

    private async Task LoadFilesAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        var generation = Interlocked.Increment(ref _fileLoadGeneration);
        Files.Clear();
        var files = _sourceProvider.GetFiles(relativePath, SelectedFilter);
        foreach (var file in files)
        {
            Files.Add(file);
        }

        SelectedFile = Files.FirstOrDefault();
        UpdateFileSelection(SelectedFile is null ? [] : [SelectedFile]);
        FileSummary = $"{Files.Count} file{(Files.Count == 1 ? string.Empty : "s")} • synthetic demo content";

        var latestRecords = await _historyRepository.GetLatestBySourcePathsAsync(
            files.Select(file => file.RelativePath).ToArray(),
            cancellationToken);
        if (generation != Volatile.Read(ref _fileLoadGeneration))
        {
            return;
        }

        foreach (var file in Files)
        {
            if (!latestRecords.TryGetValue(file.RelativePath, out var record) || record.SourceSize != file.Size)
            {
                continue;
            }

            if (IsVerifiedRecord(record, file))
            {
                file.BackupStatus = "VERIFIED";
            }
            else if (record.Status == "FAILED")
            {
                file.BackupStatus = "FAILED";
            }
        }
    }

    private static bool IsVerifiedRecord(BackupRecord record, DemoFileEntry file)
    {
        if (record.Status != "VERIFIED" ||
            record.DestinationSize != file.Size ||
            string.IsNullOrWhiteSpace(record.DestinationPath) ||
            string.IsNullOrWhiteSpace(record.SourceSha256) ||
            string.IsNullOrWhiteSpace(record.DestinationSha256) ||
            record.SourceSha256.Length != 64 ||
            record.DestinationSha256.Length != 64 ||
            !string.Equals(record.SourceSha256, record.DestinationSha256, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(record.DestinationPath))
        {
            return false;
        }

        try
        {
            return new FileInfo(record.DestinationPath).Length == file.Size;
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    private static string FormatSize(long size) => size switch
    {
        < 1024 => $"{size} B",
        < 1024 * 1024 => $"{size / 1024d:0.#} KB",
        _ => $"{size / (1024d * 1024d):0.##} MB"
    };

    private static FolderNode? FindFolder(FolderNode? node, string pathOrName)
    {
        if (node is null)
        {
            return null;
        }

        if (string.Equals(node.RelativePath, pathOrName, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(node.Name, pathOrName, StringComparison.OrdinalIgnoreCase))
        {
            return node;
        }

        foreach (var child in node.Children)
        {
            var result = FindFolder(child, pathOrName);
            if (result is not null)
            {
                return result;
            }
        }

        return null;
    }
}