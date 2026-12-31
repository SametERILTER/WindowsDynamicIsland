using System;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace WindowsDynamicIsland
{
    public class AppSettings
    {
        public bool LaunchOnStartup { get; set; } = false;
        public bool IsPinned { get; set; } = false;
        public bool ShowBattery { get; set; } = true;
        public bool EnableMarquee { get; set; } = true;
        public bool EnableBlur { get; set; } = false;
        public double BlurLevel { get; set; } = 70.0;
        public string ThemeId { get; set; } = "midnight_navy";
        public string ExpandedThemeId { get; set; } = "midnight_navy";
        public string CompactThemeId { get; set; } = "oled_black";

        // Ada Kapalıyken (Kompakt) Görünecek Ögeler:
        public bool CompactShowClock { get; set; } = true;
        public bool CompactShowDate { get; set; } = false;
        public bool CompactShowBattery { get; set; } = true;
        public bool CompactShowWeather { get; set; } = false;
        public bool CompactShowShelfPill { get; set; } = true;

        // Ekran Alıntısı (Screenshot) Entegrasyonu:
        public bool AutoShelfScreenshots { get; set; } = true;

        // Yazı Tipi (Font) Seçimi:
        public string FontFamilyId { get; set; } = "inter";

        // Ada Stili (Görünüm: "notch" vs "pill"):
        public string IslandStyle { get; set; } = "notch";
    }

    public static class SettingsManager
    {
        private static readonly string FolderPath = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "WindowsDynamicIsland");

        private static readonly string FilePath = Path.Combine(FolderPath, "settings.json");
        private const string RegistryRunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppName = "WindowsDynamicIsland";

        public static AppSettings Current { get; private set; } = new();

        public static void Load()
        {
            try
            {
                if (File.Exists(FilePath))
                {
                    string json = File.ReadAllText(FilePath);
                    var loaded = JsonSerializer.Deserialize<AppSettings>(json);
                    if (loaded != null)
                    {
                        Current = loaded;
                    }
                }
            }
            catch { }

            // Ensure valid defaults
            if (string.IsNullOrEmpty(Current.ExpandedThemeId))
            {
                Current.ExpandedThemeId = !string.IsNullOrEmpty(Current.ThemeId) ? Current.ThemeId : "midnight_navy";
            }
            if (string.IsNullOrEmpty(Current.CompactThemeId))
            {
                Current.CompactThemeId = "oled_black";
            }
            if (string.IsNullOrEmpty(Current.IslandStyle))
            {
                Current.IslandStyle = "notch";
            }

            // Sync with actual registry startup state
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, false);
                Current.LaunchOnStartup = key?.GetValue(AppName) != null;
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                if (!Directory.Exists(FolderPath))
                {
                    Directory.CreateDirectory(FolderPath);
                }

                string json = JsonSerializer.Serialize(Current, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(FilePath, json);
            }
            catch { }
        }

        public static void SetStartup(bool enable)
        {
            Current.LaunchOnStartup = enable;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(RegistryRunKey, true);
                if (key != null)
                {
                    if (enable)
                    {
                        string? exePath = Environment.ProcessPath;
                        if (!string.IsNullOrEmpty(exePath))
                        {
                            key.SetValue(AppName, $"\"{exePath}\"");
                        }
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
            }
            catch { }
            Save();
        }
    }
}

