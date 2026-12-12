using System.Windows;
using MobileBackupManager.ViewModels;

namespace MobileBackupManager.Views;

public partial class BackupHistoryWindow : Window
{
    public BackupHistoryWindow(BackupHistoryViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        Loaded += async (_, _) => await viewModel.RefreshCommand.ExecuteAsync(null);
    }

    private async void RetrySelected_OnClick(object sender, RoutedEventArgs e)
    {
        if (DataContext is not BackupHistoryViewModel viewModel ||
            viewModel.SelectedRecord is not { Status: "FAILED", DestinationFolder: not null } record)
        {
            return;
        }

        var result = MessageBox.Show(
            $"Retry copying '{record.SourceRelativePath}' to destination folder '{record.DestinationFolder}'?\n\nThe operation will use a new filename if needed, verify size and SHA-256, and add a new history record. The original source will not be modified.",
            "Confirm retry",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question,
            MessageBoxResult.No);
        if (result == MessageBoxResult.Yes)
        {
            await viewModel.RetrySelectedCommand.ExecuteAsync(null);
        }
    }
}
