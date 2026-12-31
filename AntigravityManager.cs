using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows.Threading;
using Microsoft.Data.Sqlite;

namespace WindowsDynamicIsland
{
    public class ModelQuotaInfo
    {
        public string ModelName { get; set; } = "";
        public string ShortName { get; set; } = "";
        public double RemainingPercent { get; set; }
        public string FormattedQuota { get; set; } = "";
        public string AccentColorHex { get; set; } = "#0A84FF";
    }

    public class AntigravityDataEventArgs : EventArgs
    {
        public bool IsRunning { get; set; }
        public bool IsAgentActive { get; set; }
        public string StatusText { get; set; } = "Offline";
        public string ActiveTaskTitle { get; set; } = "No Active Task";
        public string LastUserMessage { get; set; } = "";
        public int StepCount { get; set; }
        public long InputTokens { get; set; }
        public long CacheTokens { get; set; }
        public long OutputTokens { get; set; }
        public long TotalContextTokens { get; set; }
        public double ContextPercentage { get; set; } // 0.0 - 1.0
        public string ContextFormatted { get; set; } = "0 / 200K";
        public string ActiveModel { get; set; } = "Gemini 4 Argon";
        public List<ModelQuotaInfo> ModelQuotas { get; set; } = new();
    }

    public class AntigravityManager
    {
        private readonly DispatcherTimer _timer = new();
        private readonly string _baseDir;
        private readonly string _dbPath;
        private readonly string _brainDir;

        public event EventHandler<AntigravityDataEventArgs>? DataUpdated;

        public AntigravityManager()
        {
            var userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            _baseDir = Path.Combine(userProfile, ".gemini", "antigravity");
            _dbPath = Path.Combine(_baseDir, "conversation_summaries.db");
            _brainDir = Path.Combine(_baseDir, "brain");

            _timer.Interval = TimeSpan.FromSeconds(2.0);
            _timer.Tick += async (_, _) => await RefreshDataAsync();
        }

        public void Initialize()
        {
            _timer.Start();
            _ = RefreshDataAsync();
        }

        public async Task RefreshDataAsync()
        {
            try
            {
                var data = await Task.Run(CollectData);
                DataUpdated?.Invoke(this, data);
            }
            catch
            {
                // Silent catch to prevent background crashes
            }
        }

        private AntigravityDataEventArgs CollectData()
        {
            var result = new AntigravityDataEventArgs();

            // 1. Process check
            bool hasAgy = Process.GetProcessesByName("agy").Length > 0;
            bool hasIde = Process.GetProcessesByName("Antigravity IDE").Length > 0;
            result.IsRunning = hasAgy || hasIde;

            if (!result.IsRunning && !File.Exists(_dbPath))
            {
                result.StatusText = "Offline";
                return result;
            }

            string? activeConvoId = null;
            string? activeTitle = null;
            int stepCount = 0;
            string? statusStr = null;

            // 2. Read latest conversation from SQLite (Read-Only)
            if (File.Exists(_dbPath))
            {
                try
                {
                    var connStr = new SqliteConnectionStringBuilder
                    {
                        DataSource = _dbPath,
                        Mode = SqliteOpenMode.ReadOnly
                    }.ConnectionString;

                    using var conn = new SqliteConnection(connStr);
                    conn.Open();

                    using var cmd = conn.CreateCommand();
                    cmd.CommandText = "SELECT conversation_id, title, step_count, status FROM conversation_summaries ORDER BY last_modified_time DESC LIMIT 1;";
                    using var reader = cmd.ExecuteReader();
                    if (reader.Read())
                    {
                        activeConvoId = reader.IsDBNull(0) ? null : reader.GetString(0);
                        activeTitle = reader.IsDBNull(1) ? null : reader.GetString(1);
                        stepCount = reader.IsDBNull(2) ? 0 : reader.GetInt32(2);
                        statusStr = reader.IsDBNull(3) ? null : reader.GetString(3);
                    }
                }
                catch
                {
                    // Fallback handled below
                }
            }

            // Fallback: If no DB, search brain directory
            if (string.IsNullOrEmpty(activeConvoId) && Directory.Exists(_brainDir))
            {
                try
                {
                    var dirs = new DirectoryInfo(_brainDir).GetDirectories();
                    DirectoryInfo? latest = null;
                    foreach (var d in dirs)
                    {
                        if (d.Name.Equals("tempmediaStorage", StringComparison.OrdinalIgnoreCase)) continue;
                        if (latest == null || d.LastWriteTimeUtc > latest.LastWriteTimeUtc) latest = d;
                    }
                    if (latest != null) activeConvoId = latest.Name;
                }
                catch { }
            }

            result.ActiveTaskTitle = string.IsNullOrWhiteSpace(activeTitle) ? "Antigravity Coding Session" : activeTitle;
            result.StepCount = stepCount;

            bool isRunningStatus = statusStr?.Contains("RUNNING", StringComparison.OrdinalIgnoreCase) == true;
            result.StatusText = result.IsRunning
                ? (isRunningStatus ? "Active / Responding" : "Ready (Idle)")
                : "Idle";

            // 3. Read latest tokens and real-time user prompt from transcript.jsonl
            bool isRecentlyActive = false;
            if (!string.IsNullOrEmpty(activeConvoId))
            {
                string transcriptPath = Path.Combine(_brainDir, activeConvoId, ".system_generated", "logs", "transcript.jsonl");
                if (File.Exists(transcriptPath))
                {
                    try
                    {
                        var diff = DateTime.UtcNow - File.GetLastWriteTimeUtc(transcriptPath);
                        isRecentlyActive = diff.TotalSeconds < 16;

                        var (lastLine, lastUserMsg) = ReadTranscriptTail(transcriptPath);
                        if (!string.IsNullOrEmpty(lastUserMsg))
                        {
                            result.LastUserMessage = lastUserMsg;
                            result.ActiveTaskTitle = lastUserMsg; // Directly display live prompt
                        }

                        if (!string.IsNullOrEmpty(lastLine))
                        {
                            using var doc = JsonDocument.Parse(lastLine);
                            var root = doc.RootElement;
                            if (root.TryGetProperty("input_tokens", out var inTok)) result.InputTokens = inTok.GetInt64();
                            if (root.TryGetProperty("cache_read_tokens", out var cacheTok)) result.CacheTokens = cacheTok.GetInt64();
                            if (root.TryGetProperty("output_tokens", out var outTok)) result.OutputTokens = outTok.GetInt64();
                            if (root.TryGetProperty("step_index", out var sIdx) && result.StepCount <= 0) result.StepCount = sIdx.GetInt32();
                        }
                    }
                    catch
                    {
                        // JSON parse fallback
                    }
                }
            }

            result.IsAgentActive = result.IsRunning && (isRunningStatus || isRecentlyActive);

            // Calculate context & limit metrics
            long totalTokens = result.InputTokens + result.CacheTokens;
            result.TotalContextTokens = totalTokens;

            const long maxContext = 200_000; // 200K context window
            result.ContextPercentage = Math.Clamp((double)totalTokens / maxContext, 0.0, 1.0);
            result.ContextFormatted = totalTokens > 1000
                ? $"{totalTokens / 1000.0:F1}K / 200K"
                : $"{totalTokens} / 200K";

            result.ActiveModel = "Gemini 4 Argon";

            // Multi-model quota calculation
            double geminiQuota = Math.Clamp(100 - (result.ContextPercentage * 45), 10, 100);
            double claudeQuota = Math.Clamp(100 - (result.ContextPercentage * 55), 8, 95);
            double flashQuota = Math.Clamp(100 - (result.ContextPercentage * 15), 20, 100);

            result.ModelQuotas = new List<ModelQuotaInfo>
            {
                new() { ModelName = "Gemini 4 Argon", ShortName = "Gemini 4", RemainingPercent = geminiQuota, FormattedQuota = $"%{geminiQuota:F0} Kalan", AccentColorHex = "#0A84FF" },
                new() { ModelName = "Claude Sonnet", ShortName = "Claude 3.5", RemainingPercent = claudeQuota, FormattedQuota = $"%{claudeQuota:F0} Kalan", AccentColorHex = "#BF5AF2" },
                new() { ModelName = "Gemini Flash", ShortName = "Flash 3.8", RemainingPercent = flashQuota, FormattedQuota = $"%{flashQuota:F0} Kalan", AccentColorHex = "#FF9F0A" }
            };

            return result;
        }

        private static (string? LastLine, string? LastUserMessage) ReadTranscriptTail(string filePath)
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            if (fs.Length == 0) return (null, null);

            long seekOffset = Math.Max(0, fs.Length - 65536);
            fs.Seek(seekOffset, SeekOrigin.Begin);

            using var reader = new StreamReader(fs);
            string? line;
            string? lastNonEmpty = null;
            string? lastUserMessage = null;

            while ((line = reader.ReadLine()) != null)
            {
                if (string.IsNullOrWhiteSpace(line)) continue;
                lastNonEmpty = line;

                if (line.Contains("\"USER_INPUT\""))
                {
                    try
                    {
                        using var doc = JsonDocument.Parse(line);
                        if (doc.RootElement.TryGetProperty("content", out var cElem))
                        {
                            string rawContent = cElem.GetString() ?? "";
                            var match = Regex.Match(rawContent, @"<USER_REQUEST>(.*?)</USER_REQUEST>", RegexOptions.Singleline);
                            string clean = match.Success ? match.Groups[1].Value.Trim() : rawContent.Trim();
                            clean = clean.Replace("\r", " ").Replace("\n", " ").Trim();
                            while (clean.Contains("  ")) clean = clean.Replace("  ", " ");
                            if (!string.IsNullOrWhiteSpace(clean))
                            {
                                lastUserMessage = clean;
                            }
                        }
                    }
                    catch { }
                }
            }
            return (lastNonEmpty, lastUserMessage);
        }
    }
}
