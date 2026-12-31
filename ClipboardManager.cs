using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;

namespace WindowsDynamicIsland
{
    public enum ClipboardItemType
    {
        Text,
        Url,
        Code,
        ColorHex
    }

    public class ClipboardItem
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Content { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
        public ClipboardItemType ItemType { get; set; } = ClipboardItemType.Text;
        public string? ColorHex { get; set; }
        public int CharCount => Content.Length;
        public int LineCount => Content.Split('\n').Length;

        public string GetRelativeTime()
        {
            var diff = DateTime.UtcNow - Timestamp;
            if (diff.TotalSeconds < 30) return "Just now";
            if (diff.TotalMinutes < 1) return $"{(int)diff.TotalSeconds}s ago";
            if (diff.TotalHours < 1) return $"{(int)diff.TotalMinutes}m ago";
            if (diff.TotalDays < 1) return $"{(int)diff.TotalHours}h ago";
            return Timestamp.ToLocalTime().ToString("dd.MM HH:mm");
        }
    }

    public class ClipboardManager
    {
        private static readonly string StoragePath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsDynamicIsland",
            "clipboard_history.json"
        );

        private readonly List<ClipboardItem> _items = new();
        private readonly object _lock = new();
        private bool _isInternalCopy = false;

        public event EventHandler? ClipboardUpdated;

        public IReadOnlyList<ClipboardItem> Items
        {
            get
            {
                lock (_lock)
                {
                    return _items.ToList();
                }
            }
        }

        public ClipboardManager()
        {
            LoadHistory();
        }

        public void OnClipboardChanged()
        {
            if (_isInternalCopy)
            {
                _isInternalCopy = false;
                return;
            }

            // Retry up to 3 times to handle other apps locking the clipboard
            Task.Run(async () =>
            {
                for (int attempt = 0; attempt < 3; attempt++)
                {
                    try
                    {
                        string? text = null;
                        await Application.Current.Dispatcher.InvokeAsync(() =>
                        {
                            if (Clipboard.ContainsText())
                            {
                                text = Clipboard.GetText();
                            }
                        });

                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            AddItem(text);
                            break;
                        }
                    }
                    catch
                    {
                        await Task.Delay(60);
                    }
                }
            });
        }

        public void AddItem(string content)
        {
            if (string.IsNullOrWhiteSpace(content)) return;
            content = content.Trim();

            lock (_lock)
            {
                // Deduplicate: If already exists, remove it and re-insert at top
                var existing = _items.FirstOrDefault(x => string.Equals(x.Content, content, StringComparison.Ordinal));
                if (existing != null)
                {
                    _items.Remove(existing);
                }

                var itemType = DetectType(content, out string? colorHex);

                var newItem = new ClipboardItem
                {
                    Content = content,
                    Timestamp = DateTime.UtcNow,
                    ItemType = itemType,
                    ColorHex = colorHex
                };

                _items.Insert(0, newItem);

                // Keep maximum 25 items
                while (_items.Count > 25)
                {
                    _items.RemoveAt(_items.Count - 1);
                }
            }

            SaveHistory();
            Application.Current?.Dispatcher.InvokeAsync(() => ClipboardUpdated?.Invoke(this, EventArgs.Empty));
        }

        public void CopyToClipboard(string content)
        {
            try
            {
                _isInternalCopy = true;
                Clipboard.SetDataObject(new DataObject(DataFormats.UnicodeText, content), true);
            }
            catch { }
        }

        public void RemoveItem(string id)
        {
            lock (_lock)
            {
                _items.RemoveAll(x => x.Id == id);
            }
            SaveHistory();
            Application.Current?.Dispatcher.InvokeAsync(() => ClipboardUpdated?.Invoke(this, EventArgs.Empty));
        }

        public void ClearAll()
        {
            lock (_lock)
            {
                _items.Clear();
            }
            SaveHistory();
            Application.Current?.Dispatcher.InvokeAsync(() => ClipboardUpdated?.Invoke(this, EventArgs.Empty));
        }

        private static ClipboardItemType DetectType(string text, out string? colorHex)
        {
            colorHex = null;

            // 1. Color Hex code check (e.g. #FF453A, #0A84FF, #FFF)
            var hexMatch = Regex.Match(text.Trim(), @"^#([A-Fa-f0-9]{6}|[A-Fa-f0-9]{8}|[A-Fa-f0-9]{3})$");
            if (hexMatch.Success)
            {
                colorHex = text.Trim();
                return ClipboardItemType.ColorHex;
            }

            // 2. URL check
            if (Uri.TryCreate(text, UriKind.Absolute, out var uri) &&
                (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps))
            {
                return ClipboardItemType.Url;
            }

            // 3. Code detection
            if (text.Contains("{") && text.Contains("}") ||
                text.Contains("=>") ||
                text.Contains("</") ||
                Regex.IsMatch(text, @"\b(function|class|const|let|var|def|import|public|private|namespace|void|int|string|return)\b") ||
                (text.Contains('\n') && (text.Contains("    ") || text.Contains('\t'))))
            {
                return ClipboardItemType.Code;
            }

            return ClipboardItemType.Text;
        }

        private void LoadHistory()
        {
            try
            {
                if (File.Exists(StoragePath))
                {
                    string json = File.ReadAllText(StoragePath);
                    var list = JsonSerializer.Deserialize<List<ClipboardItem>>(json);
                    if (list != null)
                    {
                        lock (_lock)
                        {
                            _items.Clear();
                            _items.AddRange(list.Take(25));
                        }
                    }
                }
            }
            catch { }
        }

        private void SaveHistory()
        {
            try
            {
                string dir = Path.GetDirectoryName(StoragePath)!;
                if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);

                string json;
                lock (_lock)
                {
                    json = JsonSerializer.Serialize(_items, new JsonSerializerOptions { WriteIndented = false });
                }
                File.WriteAllText(StoragePath, json);
            }
            catch { }
        }
    }
}

