using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace WindowsDynamicIsland
{
    public class ShelfItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString();
        public string FilePath { get; set; } = "";
        public string FileName { get; set; } = "";
        public string FileExtension { get; set; } = "";
        public string FileSizeFormatted { get; set; } = "";
        public bool IsImage { get; set; }
        public BitmapImage? Thumbnail { get; set; }
        public Brush AccentBrush { get; set; } = Brushes.SlateGray;

        public static ShelfItem FromFilePath(string path)
        {
            var item = new ShelfItem
            {
                FilePath = path,
                FileName = Path.GetFileName(path)
            };

            try
            {
                var fi = new FileInfo(path);
                item.FileExtension = fi.Extension.TrimStart('.').ToUpperInvariant();
                item.FileSizeFormatted = FormatFileSize(fi.Length);

                string ext = fi.Extension.ToLowerInvariant();
                item.IsImage = ext is ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" or ".ico";

                if (item.IsImage)
                {
                    try
                    {
                        var bmp = new BitmapImage();
                        bmp.BeginInit();
                        bmp.UriSource = new Uri(path);
                        bmp.DecodePixelWidth = 96;
                        bmp.CacheOption = BitmapCacheOption.OnLoad;
                        bmp.EndInit();
                        bmp.Freeze();
                        item.Thumbnail = bmp;
                    }
                    catch
                    {
                        item.IsImage = false;
                    }
                }

                item.AccentBrush = GetAccentBrush(ext);
            }
            catch
            {
                item.FileSizeFormatted = "Unknown";
                item.FileExtension = "FILE";
            }

            return item;
        }

        private static string FormatFileSize(long bytes)
        {
            if (bytes < 1024) return $"{bytes} B";
            if (bytes < 1024 * 1024) return $"{bytes / 1024.0:F1} KB";
            if (bytes < 1024 * 1024 * 1024) return $"{bytes / (1024.0 * 1024):F1} MB";
            return $"{bytes / (1024.0 * 1024 * 1024):F1} GB";
        }

        private static Brush GetAccentBrush(string ext) => ext switch
        {
            ".png" or ".jpg" or ".jpeg" or ".bmp" or ".gif" or ".webp" or ".ico" => new SolidColorBrush(Color.FromRgb(175, 82, 222)), // Purple
            ".pdf" => new SolidColorBrush(Color.FromRgb(255, 69, 58)), // Red
            ".zip" or ".rar" or ".7z" or ".tar" or ".gz" => new SolidColorBrush(Color.FromRgb(255, 159, 10)), // Orange
            ".mp3" or ".wav" or ".flac" or ".mp4" or ".mkv" or ".mov" => new SolidColorBrush(Color.FromRgb(48, 209, 88)), // Green
            ".cs" or ".xaml" or ".py" or ".js" or ".ts" or ".html" or ".css" or ".json" => new SolidColorBrush(Color.FromRgb(10, 132, 255)), // Blue
            ".exe" or ".msi" => new SolidColorBrush(Color.FromRgb(100, 210, 255)), // Cyan
            _ => new SolidColorBrush(Color.FromRgb(142, 142, 147)) // Gray
        };
    }
}

