using System.Windows.Media;
using CommunityToolkit.Mvvm.ComponentModel;

namespace MobileBackupManager.Models;

public partial class DemoFileEntry : ObservableObject
{
    public required string Name { get; init; }
    public required string RelativePath { get; init; }
    public required string FullPath { get; init; }
    public required string Extension { get; init; }
    public required string SizeText { get; init; }
    public required long Size { get; init; }
    public ImageSource? Thumbnail { get; init; }
    public ImageSource? Preview { get; init; }
    public bool IsVideo => Extension is ".MP4" or ".MOV" or ".MKV" or ".AVI" or ".3GP" or ".WEBM" or ".M4V";

    [ObservableProperty]
    private string backupStatus = "PENDING";
}
