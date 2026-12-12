using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using MobileBackupManager.Data.Repositories;
using MobileBackupManager.Models;
using MobileBackupManager.Services;

namespace MobileBackupManager.ViewModels;

public partial class BackupHistoryViewModel : ObservableObject
{
    private readonly BackupHistoryRepository _repository;
    private readonly LocalDemoCopyService _copyService;

    public BackupHistoryViewModel(BackupHistoryRepository repository, LocalDemoCopyService copyService)
    {
        _repository = repository;
        _copyService = copyService;
    }

    public ObservableCollection<BackupRecord> Records { get; } = [];

    [ObservableProperty]
    private BackupRecord? selectedRecord;

    [ObservableProperty]
    private string summary = "Loading backup history...";

    [ObservableProperty]
    private string? loadError;

    [ObservableProperty]
    private bool isRetrying;

    public bool CanRetrySelectedRecord => SelectedRecord is { Status: "FAILED", DestinationFolder: not null } && !IsRetrying;

    [RelayCommand]
    private async Task RefreshAsync(CancellationToken cancellationToken)
    {
        LoadError = null;
        try
        {
            var records = await _repository.GetRecentAsync(500, cancellationToken);
            Records.Clear();
            foreach (var record in records)
            {
                Records.Add(record);
            }

            var verified = records.Count(record => record.Status == "VERIFIED");
            var failed = records.Count(record => record.Status == "FAILED");
            Summary = $"{records.Count} records • {verified} verified • {failed} failed";
        }
        catch (Exception exception)
        {
            LoadError = exception.Message;
            Summary = "History could not be loaded.";
        }
    }

    partial void OnSelectedRecordChanged(BackupRecord? value)
    {
        OnPropertyChanged(nameof(CanRetrySelectedRecord));
        RetrySelectedCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsRetryingChanged(bool value)
    {
        OnPropertyChanged(nameof(CanRetrySelectedRecord));
        RetrySelectedCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand(CanExecute = nameof(CanRetrySelectedRecord))]
    private async Task RetrySelectedAsync(CancellationToken cancellationToken)
    {
        if (SelectedRecord is not { Status: "FAILED", DestinationFolder: not null } failedRecord)
        {
            return;
        }

        IsRetrying = true;
        try
        {
            var result = await _copyService.CopyAndVerifyAsync(
                failedRecord.SourceRelativePath,
                failedRecord.DestinationFolder,
                cancellationToken);
            await _repository.AddAsync(new BackupRecord(
                0,
                failedRecord.FileName,
                failedRecord.SourceRelativePath,
                failedRecord.SourceSize,
                result.DestinationPath,
                result.Size,
                result.Sha256,
                result.Sha256,
                "VERIFIED",
                null,
                DateTimeOffset.UtcNow,
                failedRecord.DestinationFolder), cancellationToken);
            Summary = $"Retry verified: {failedRecord.FileName} • SHA-256 {result.Sha256[..12]}";
            await RefreshAsync(cancellationToken);
        }
        catch (OperationCanceledException)
        {
            Summary = "Retry cancelled. The original source was not changed.";
        }
        catch (Exception exception)
        {
            await _repository.AddAsync(new BackupRecord(
                0,
                failedRecord.FileName,
                failedRecord.SourceRelativePath,
                failedRecord.SourceSize,
                null,
                null,
                null,
                null,
                "FAILED",
                exception.Message,
                DateTimeOffset.UtcNow,
                failedRecord.DestinationFolder), cancellationToken);
            LoadError = exception.Message;
            Summary = $"Retry failed: {failedRecord.FileName}";
            await RefreshAsync(cancellationToken);
        }
        finally
        {
            IsRetrying = false;
        }
    }
}
