using System.IO;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MobileBackupManager.Models;

namespace MobileBackupManager.Providers;

public sealed class LocalDemoSourceProvider
{
    private static readonly string[] DemoFolders =
    [
        "DCIM/Camera",
        "DCIM/Screenshots",
        "Pictures/WhatsApp Images",
        "Pictures/Instagram",
        "Movies",
        "Download",
        "Documents",
        "Music",
        "Android/data",
        "Android/media",
        "Android/obb",
        "Notifications",
        "Ringtones"
    ];

    private readonly string _sourceRoot;

    public LocalDemoSourceProvider(string sourceRoot)
    {
        _sourceRoot = Path.GetFullPath(sourceRoot);
    }

    public string SourceRoot => _sourceRoot;

    public void EnsureDemoLibrary()
    {
        Directory.CreateDirectory(_sourceRoot);
        foreach (var folder in DemoFolders)
        {
            Directory.CreateDirectory(Path.Combine(_sourceRoot, folder.Replace('/', Path.DirectorySeparatorChar)));
        }

        CreateIllustrationIfMissing("DCIM/Camera/Demo_Sunset.png", Color.FromRgb(235, 133, 87), Color.FromRgb(68, 87, 130), 0);
        CreateIllustrationIfMissing("DCIM/Camera/Demo_Garden.png", Color.FromRgb(104, 170, 130), Color.FromRgb(235, 187, 105), 1);
        CreateIllustrationIfMissing("Pictures/WhatsApp Images/Shared_Family.png", Color.FromRgb(111, 169, 181), Color.FromRgb(231, 173, 135), 2);

        var notePath = Path.Combine(_sourceRoot, "Documents", "Demo_Notes.txt");
        if (!File.Exists(notePath))
        {
            File.WriteAllText(notePath, "Synthetic Mobile Backup Manager demo document.\r\nNo personal or phone data is included.\r\n");
        }
    }

    public FolderNode GetFolderTree()
    {
        var root = new FolderNode { Name = "Internal Storage", RelativePath = string.Empty };
        var nodes = new Dictionary<string, FolderNode>(StringComparer.OrdinalIgnoreCase)
        {
            [string.Empty] = root
        };

        foreach (var directory in Directory.EnumerateDirectories(_sourceRoot, "*", SearchOption.AllDirectories)
                     .OrderBy(path => path, StringComparer.OrdinalIgnoreCase))
        {
            var relativePath = Path.GetRelativePath(_sourceRoot, directory);
            var parentPath = Path.GetDirectoryName(relativePath) ?? string.Empty;
            parentPath = parentPath.Replace(Path.DirectorySeparatorChar, '/');
            var normalizedPath = relativePath.Replace(Path.DirectorySeparatorChar, '/');
            if (!nodes.TryGetValue(parentPath, out var parent))
            {
                continue;
            }

            var node = new FolderNode
            {
                Name = Path.GetFileName(directory),
                RelativePath = normalizedPath
            };
            parent.Children.Add(node);
            nodes[normalizedPath] = node;
        }

        return root;
    }

    public IReadOnlyList<DemoFileEntry> GetFiles(string relativeFolder, string filter)
    {
        var folderPath = Path.GetFullPath(Path.Combine(_sourceRoot, relativeFolder.Replace('/', Path.DirectorySeparatorChar)));
        var pathFromRoot = Path.GetRelativePath(_sourceRoot, folderPath);
        if (Path.IsPathRooted(pathFromRoot) || pathFromRoot == ".." || pathFromRoot.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
        {
            throw new InvalidOperationException("The selected folder is outside demo storage.");
        }

        if (!Directory.Exists(folderPath))
        {
            return [];
        }

        return Directory.EnumerateFiles(folderPath)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .Select(CreateFileEntry)
            .Where(file => MatchesFilter(file.Extension, filter))
            .ToArray();
    }

    private DemoFileEntry CreateFileEntry(string path)
    {
        var info = new FileInfo(path);
        var extension = info.Extension.ToUpperInvariant();
        return new DemoFileEntry
        {
            Name = info.Name,
            RelativePath = Path.GetRelativePath(_sourceRoot, path).Replace(Path.DirectorySeparatorChar, '/'),
            FullPath = info.FullName,
            Extension = extension,
            SizeText = info.Length < 1024 ? $"{info.Length} B" : $"{info.Length / 1024d:0.#} KB",
            Size = info.Length,
            Thumbnail = IsImage(extension) ? LoadImage(path, 176) : null,
            Preview = IsImage(extension) ? LoadImage(path, 960) : null
        };
    }

    private static ImageSource? LoadImage(string path, int decodePixelWidth)
    {
        try
        {
            var image = new BitmapImage();
            image.BeginInit();
            image.CacheOption = BitmapCacheOption.OnLoad;
            image.DecodePixelWidth = decodePixelWidth;
            image.UriSource = new Uri(path);
            image.EndInit();
            image.Freeze();
            return image;
        }
        catch (IOException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    private void CreateIllustrationIfMissing(string relativePath, Color background, Color accent, int style)
    {
        var path = Path.Combine(_sourceRoot, relativePath.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(path))
        {
            return;
        }

        var visual = new DrawingVisual();
        using (var context = visual.RenderOpen())
        {
            context.DrawRectangle(new SolidColorBrush(background), null, new Rect(0, 0, 480, 320));
            context.DrawRectangle(new LinearGradientBrush(Color.FromArgb(0, 20, 27, 38), Color.FromArgb(220, 20, 27, 38), 90), null, new Rect(0, 150, 480, 170));

            if (style == 0)
            {
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 215, 143)), null, new Point(335, 106), 52, 52);
                context.DrawGeometry(new SolidColorBrush(accent), null, Polygon((0, 290), (124, 158), (229, 290)));
                context.DrawGeometry(new SolidColorBrush(Color.FromRgb(43, 62, 78)), null, Polygon((120, 300), (290, 142), (480, 300)));
            }
            else if (style == 1)
            {
                context.DrawRectangle(new SolidColorBrush(Color.FromRgb(53, 105, 78)), null, new Rect(0, 238, 480, 82));
                for (var index = 0; index < 6; index++)
                {
                    var x = 56 + index * 75;
                    context.DrawLine(new Pen(new SolidColorBrush(Color.FromRgb(54, 117, 80)), 8), new Point(x, 282), new Point(x + 16, 145 + (index % 2) * 28));
                    context.DrawEllipse(new SolidColorBrush(accent), null, new Point(x + 16, 142 + (index % 2) * 28), 25, 25);
                    context.DrawEllipse(new SolidColorBrush(Color.FromRgb(255, 239, 195)), null, new Point(x + 16, 142 + (index % 2) * 28), 8, 8);
                }
            }
            else
            {
                context.DrawRectangle(new SolidColorBrush(Color.FromRgb(48, 91, 103)), null, new Rect(0, 228, 480, 92));
                context.DrawEllipse(new SolidColorBrush(accent), null, new Point(156, 162), 48, 58);
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(241, 203, 164)), null, new Point(156, 116), 27, 27);
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(224, 152, 126)), null, new Point(299, 168), 48, 58);
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(244, 211, 176)), null, new Point(299, 121), 27, 27);
                context.DrawEllipse(new SolidColorBrush(Color.FromRgb(245, 220, 170)), null, new Point(385, 80), 32, 32);
            }
        }

        var bitmap = new RenderTargetBitmap(480, 320, 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);

        static System.Windows.Media.Geometry Polygon(params (double X, double Y)[] points)
        {
            var geometry = new StreamGeometry();
            using var context = geometry.Open();
            context.BeginFigure(new Point(points[0].X, points[0].Y), true, true);
            context.PolyLineTo(points.Skip(1).Select(point => new Point(point.X, point.Y)).ToArray(), true, false);
            geometry.Freeze();
            return geometry;
        }
    }

    private static bool IsImage(string extension) => extension is ".PNG" or ".JPG" or ".JPEG" or ".BMP";

    private static bool IsVideo(string extension) => extension is ".MP4" or ".MOV" or ".MKV" or ".AVI" or ".3GP" or ".WEBM" or ".M4V";

    private static bool MatchesFilter(string extension, string filter) => filter switch
    {
        "Photos" => IsImage(extension),
        "Videos" => IsVideo(extension),
        "Documents" => extension is ".PDF" or ".DOCX" or ".XLSX" or ".TXT",
        _ => true
    };
}