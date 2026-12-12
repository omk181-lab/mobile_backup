using System.Windows;
using System.Windows.Controls;
using System.IO;
using MobileBackupManager.Models;
using MobileBackupManager.Providers;
using MobileBackupManager.Services;
using MobileBackupManager.ViewModels;
using MobileBackupManager.Views;
using System.Linq;
using MobileBackupManager.Data.Repositories;
using System.ComponentModel;
using System.Windows.Threading;

namespace MobileBackupManager;

public partial class MainWindow : Window
{
    private readonly BackupHistoryRepository _historyRepository;
    private readonly DispatcherTimer _videoTimelineTimer;
    private bool _isDraggingVideoTimeline;
    private bool _isUpdatingVideoTimeline;

    public MainWindow()
    {
        InitializeComponent();
        var sourceRoot = Path.Combine(AppContext.BaseDirectory, "DemoData", "MobileStorage");
        var destinationRoot = Path.Combine(AppContext.BaseDirectory, "DemoData", "BackupDestination");
        var destinationService = new LocalDemoDestinationService(destinationRoot);
        var historyPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MobileBackupManager",
            "demo-backup-history.db");
        _historyRepository = new BackupHistoryRepository(historyPath);
        var viewModel = new OrganizerViewModel(
            new LocalDemoSourceProvider(sourceRoot),
            destinationService,
            new LocalDemoCopyService(sourceRoot, destinationRoot),
            _historyRepository);
        DataContext = viewModel;
        viewModel.PropertyChanged += OrganizerViewModel_OnPropertyChanged;
        _videoTimelineTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _videoTimelineTimer.Tick += VideoTimelineTimer_OnTick;
        Loaded += async (_, _) => await viewModel.RefreshSourceCommand.ExecuteAsync(null);
        Closed += (_, _) => StopVideoPlayback();
    }

    private void OrganizerViewModel_OnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(OrganizerViewModel.SelectedFile) && DataContext is OrganizerViewModel viewModel)
        {
            ShowSelectedFile(viewModel.SelectedFile);
        }
    }

    private void ShowSelectedFile(DemoFileEntry? file)
    {
        StopVideoPlayback();
        VideoErrorText.Visibility = Visibility.Collapsed;
        VideoPlayerPanel.Visibility = file?.IsVideo == true ? Visibility.Visible : Visibility.Collapsed;
        ImagePreview.Visibility = file?.IsVideo == true ? Visibility.Collapsed : Visibility.Visible;
        VideoTimeline.Value = 0;
        VideoTimeline.Maximum = 1;
        VideoElapsedText.Text = "00:00";
        VideoDurationText.Text = "--:--";
        VideoPlayPauseButton.Content = "Play";

        if (file?.IsVideo != true)
        {
            VideoPlayer.Source = null;
            return;
        }

        try
        {
            VideoPlayer.Source = new Uri(file.FullPath, UriKind.Absolute);
        }
        catch (UriFormatException)
        {
            VideoErrorText.Text = "The original video path is invalid.";
            VideoErrorText.Visibility = Visibility.Visible;
        }
    }

    private void VideoPlayer_OnMediaOpened(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.NaturalDuration.HasTimeSpan)
        {
            var duration = VideoPlayer.NaturalDuration.TimeSpan;
            VideoTimeline.Maximum = Math.Max(1, duration.TotalSeconds);
            VideoDurationText.Text = FormatVideoTime(duration);
            VideoPlayer.Position = TimeSpan.Zero;
            VideoPlayer.Play();
            VideoPlayPauseButton.Content = "Pause";
            _videoTimelineTimer.Start();
        }
        else
        {
            VideoErrorText.Text = "This video does not report a playable duration.";
            VideoErrorText.Visibility = Visibility.Visible;
        }
    }

    private void VideoPlayer_OnMediaFailed(object sender, ExceptionRoutedEventArgs e)
    {
        _videoTimelineTimer.Stop();
        VideoPlayPauseButton.Content = "Play";
        VideoErrorText.Text = $"This original video could not be played by the codecs available on this PC. {e.ErrorException.Message}";
        VideoErrorText.Visibility = Visibility.Visible;
    }

    private void VideoPlayer_OnMediaEnded(object sender, RoutedEventArgs e)
    {
        _videoTimelineTimer.Stop();
        VideoPlayPauseButton.Content = "Replay";
    }

    private void VideoPlayPause_OnClick(object sender, RoutedEventArgs e)
    {
        if (VideoPlayer.Source is null)
        {
            return;
        }

        if (VideoPlayer.CanPause && VideoPlayPauseButton.Content?.ToString() == "Pause")
        {
            VideoPlayer.Pause();
            VideoPlayPauseButton.Content = "Play";
            _videoTimelineTimer.Stop();
            return;
        }

        if (VideoPlayPauseButton.Content?.ToString() == "Replay")
        {
            VideoPlayer.Position = TimeSpan.Zero;
        }

        VideoPlayer.Play();
        VideoPlayPauseButton.Content = "Pause";
        _videoTimelineTimer.Start();
    }

    private void VideoTimeline_OnValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!_isUpdatingVideoTimeline && _isDraggingVideoTimeline && VideoPlayer.Source is not null)
        {
            VideoPlayer.Position = TimeSpan.FromSeconds(VideoTimeline.Value);
        }
    }

    private void VideoTimeline_OnDragStarted(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _isDraggingVideoTimeline = true;
    }

    private void VideoTimeline_OnDragCompleted(object sender, System.Windows.Input.MouseButtonEventArgs e)
    {
        _isDraggingVideoTimeline = false;
        if (VideoPlayer.Source is not null)
        {
            VideoPlayer.Position = TimeSpan.FromSeconds(VideoTimeline.Value);
        }
    }

    private void VideoTimelineTimer_OnTick(object? sender, EventArgs e)
    {
        if (VideoPlayer.Source is null || _isDraggingVideoTimeline)
        {
            return;
        }

        _isUpdatingVideoTimeline = true;
        VideoTimeline.Value = Math.Clamp(VideoPlayer.Position.TotalSeconds, VideoTimeline.Minimum, VideoTimeline.Maximum);
        VideoElapsedText.Text = FormatVideoTime(VideoPlayer.Position);
        _isUpdatingVideoTimeline = false;
    }

    private void StopVideoPlayback()
    {
        _videoTimelineTimer?.Stop();
        if (VideoPlayer?.Source is not null)
        {
            VideoPlayer.Stop();
            VideoPlayer.Source = null;
        }
    }

    private static string FormatVideoTime(TimeSpan time) => time.TotalHours >= 1
        ? time.ToString(@"h\:mm\:ss")
        : time.ToString(@"m\:ss");

    private async void SourceFolders_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is OrganizerViewModel viewModel && e.NewValue is FolderNode folder)
        {
            await viewModel.SelectFolderAsync(folder);
        }
    }

    private void DestinationFolders_OnSelectedItemChanged(object sender, RoutedPropertyChangedEventArgs<object> e)
    {
        if (DataContext is OrganizerViewModel viewModel && e.NewValue is FolderNode folder)
        {
            viewModel.SelectedDestinationFolder = folder;
        }
    }

    private void DeleteDestinationFolder_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not OrganizerViewModel viewModel || viewModel.SelectedDestinationFolder is not { RelativePath.Length: > 0 } folder)
        {
            return;
        }

        var result = MessageBox.Show(
            $"Delete the empty destination folder '{folder.Name}'?\n\nOnly an empty folder inside the demo backup destination can be deleted. Source files are never affected.",
            "Delete destination folder",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning,
            MessageBoxResult.No);
        if (result != MessageBoxResult.Yes)
        {
            return;
        }

        if (!viewModel.DeleteSelectedDestinationFolder(out var error))
        {
            MessageBox.Show(error, "Folder not deleted", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void CreateDestinationFolder_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not OrganizerViewModel viewModel)
        {
            return;
        }

        var dialog = new CreateFolderDialog { Owner = this };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        if (!viewModel.CreateSelectedDestinationFolder(dialog.FolderName, out var error))
        {
            MessageBox.Show(error, "Folder not created", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    private void SourceFiles_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (DataContext is OrganizerViewModel viewModel && sender is ListBox fileList)
        {
            viewModel.UpdateFileSelection(fileList.SelectedItems.Cast<DemoFileEntry>());
        }
    }

    private async void CopySelectedFiles_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not OrganizerViewModel viewModel ||
            viewModel.SelectedFiles.Count < 2 ||
            viewModel.SelectedDestinationFolder is not { } destinationFolder)
        {
            return;
        }

        var files = viewModel.SelectedFiles.ToArray();
        var totalSize = files.Sum(file => file.Size);
        var alreadyVerifiedCount = files.Count(file => file.BackupStatus == "VERIFIED");
        int conflictCount;
        try
        {
            conflictCount = viewModel.GetSelectedFileConflictCount();
        }
        catch (Exception exception)
        {
            MessageBox.Show(exception.Message, "Cannot prepare copy", MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        var confirmation = MessageBox.Show(
            $"Copy {files.Length} selected files ({FormatSize(totalSize)}) to '{destinationFolder.RelativePath}'?\n\nAlready verified in this session: {alreadyVerifiedCount}\nPotential filename conflicts: {conflictCount}. Conflicting files will receive numbered names; nothing will be overwritten.",
            "Confirm batch copy",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (confirmation == MessageBoxResult.Yes)
        {
            await viewModel.CopyFilesAsync(files);
        }
    }

    private static string FormatSize(long size) => size switch
    {
        < 1024 => $"{size} B",
        < 1024 * 1024 => $"{size / 1024d:0.#} KB",
        _ => $"{size / (1024d * 1024d):0.##} MB"
    };

    private void OpenHistory_OnClick(object sender, RoutedEventArgs e)
    {
        var sourceRoot = Path.Combine(AppContext.BaseDirectory, "DemoData", "MobileStorage");
        var destinationRoot = Path.Combine(AppContext.BaseDirectory, "DemoData", "BackupDestination");
        var historyWindow = new BackupHistoryWindow(new BackupHistoryViewModel(
            _historyRepository,
            new LocalDemoCopyService(sourceRoot, destinationRoot)))
        {
            Owner = this
        };
        historyWindow.ShowDialog();
    }
}