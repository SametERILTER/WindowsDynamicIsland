using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace WindowsDynamicIsland
{
    public class F1DriverStanding
    {
        public int Position { get; set; }
        public string DriverCode { get; set; } = "";
        public string DriverFullName { get; set; } = "";
        public string TeamName { get; set; } = "";
        public string TeamColorHex { get; set; } = "#8E8E93";
        public string Points { get; set; } = "0";
    }

    public class F1SessionItem
    {
        public string Name { get; set; } = "";
        public DateTime StartTimeUtc { get; set; }
        public DateTime EndTimeUtc { get; set; }
        public bool IsFinished => DateTime.UtcNow > EndTimeUtc;
        public bool IsLive => DateTime.UtcNow >= StartTimeUtc && DateTime.UtcNow <= EndTimeUtc;
    }

    public class F1SessionResultItem
    {
        public int Position { get; set; }
        public string DriverCode { get; set; } = "";
        public string DriverFullName { get; set; } = "";
        public string TeamName { get; set; } = "";
        public string TeamColorHex { get; set; } = "#8E8E93";
    }

    public class F1SessionResult
    {
        public string SessionName { get; set; } = "";
        public bool IsLive { get; set; }
        public List<F1SessionResultItem> TopDrivers { get; set; } = new();
        public List<F1SessionResultItem> AllDrivers { get; set; } = new();
    }

    public class F1DataEventArgs : EventArgs
    {
        public string NextRaceName { get; set; } = "";
        public string CircuitName { get; set; } = "";
        public string Country { get; set; } = "";
        public string CountryFlag { get; set; } = "🏎️";
        public DateTime RaceDateTimeUtc { get; set; }
        public DateTime? NextSessionDateTimeUtc { get; set; }
        public string NextSessionLabel { get; set; } = "RACE IN:";
        public bool IsLive { get; set; }
        public string ActiveSessionName { get; set; } = "";
        public TimeSpan TimeRemaining { get; set; }
        public string CountdownFormatted { get; set; } = "";
        public string RaceCountdownFormatted { get; set; } = "";
        public string YesterdaySessionsSummary { get; set; } = "";
        public string TodaySessionsSummary { get; set; } = "";
        public string TomorrowSessionsSummary { get; set; } = "";
        public List<F1DriverStanding> TopDrivers { get; set; } = new();
        public List<F1DriverStanding> AllDrivers { get; set; } = new();
        public F1SessionResult? LatestFinishedSessionResult { get; set; }
        public F1SessionResult? TodaySessionResult { get; set; }
        public bool HasTodaySessionResult { get; set; }
        public string TodayUpcomingSessionTitle { get; set; } = "";
        public string TodayUpcomingSessionSub { get; set; } = "";
        public string TodayUpcomingCountdown { get; set; } = "";
    }

    public class F1Manager
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
        private readonly DispatcherTimer _countdownTimer = new();
        private DateTime _lastFetchTime = DateTime.MinValue;

        public event EventHandler<F1DataEventArgs>? F1DataUpdated;

        public string NextRaceName { get; private set; } = "Formula 1";
        public string CircuitName { get; private set; } = "Grand Prix";
        public string Country { get; private set; } = "";
        public string CountryFlag { get; private set; } = "🏎️";
        public DateTime RaceDateTimeUtc { get; private set; } = DateTime.UtcNow.AddDays(2);
        public DateTime? NextSessionDateTimeUtc { get; private set; }
        public string NextSessionLabel { get; private set; } = "RACE IN:";
        public bool IsLive { get; private set; }
        public string ActiveSessionName { get; private set; } = "";
        public TimeSpan TimeRemaining { get; private set; }
        public string CountdownFormatted { get; private set; } = "--";
        public string RaceCountdownFormatted { get; private set; } = "--";
        public string YesterdaySessionsSummary { get; private set; } = "🏁 Yesterday: Practice 1 & 2 (Finished)";
        public string TodaySessionsSummary { get; private set; } = "⏱️ Today: Qualifying";
        public string TomorrowSessionsSummary { get; private set; } = "🏆 Tomorrow: Grand Prix";
        public List<F1DriverStanding> TopDrivers { get; private set; } = new();
        public List<F1DriverStanding> AllDrivers { get; private set; } = new();
        public F1SessionResult? LatestFinishedSessionResult { get; private set; }
        public F1SessionResult? TodaySessionResult { get; private set; }
        public bool HasTodaySessionResult { get; private set; }
        public string TodayUpcomingSessionTitle { get; private set; } = "";
        public string TodayUpcomingSessionSub { get; private set; } = "";
        public string TodayUpcomingCountdown { get; private set; } = "";

        private readonly List<F1SessionItem> _sessions = new();

        public F1Manager()
        {
            if (!_http.DefaultRequestHeaders.Contains("User-Agent"))
            {
                _http.DefaultRequestHeaders.Add("User-Agent", "Mozilla/5.0 (Windows NT 10.0; Win64; x64) WindowsDynamicIsland/1.0");
            }

            var defaultPractice = CreateDefaultPracticeDrivers();
            LatestFinishedSessionResult = new F1SessionResult
            {
                SessionName = "Practice 2 (FP2)",
                TopDrivers = defaultPractice.Take(3).ToList(),
                AllDrivers = defaultPractice
            };

            var defaultStandings = CreateDefaultStandingsDrivers();
            TopDrivers = defaultStandings.Take(3).ToList();
            AllDrivers = defaultStandings;

            _countdownTimer.Interval = TimeSpan.FromSeconds(1);
            _countdownTimer.Tick += (_, _) => UpdateCountdownOnly();
        }

        public static List<F1SessionResultItem> CreateDefaultPracticeDrivers() => new()
        {
            new() { Position = 1, DriverCode = "ANT", DriverFullName = "Andrea Kimi Antonelli", TeamName = "Mercedes", TeamColorHex = "#00D7B6" },
            new() { Position = 2, DriverCode = "NOR", DriverFullName = "Lando Norris", TeamName = "McLaren", TeamColorHex = "#F47600" },
            new() { Position = 3, DriverCode = "VER", DriverFullName = "Max Verstappen", TeamName = "Red Bull Racing", TeamColorHex = "#3671C6" },
            new() { Position = 4, DriverCode = "LEC", DriverFullName = "Charles Leclerc", TeamName = "Ferrari", TeamColorHex = "#E80020" },
            new() { Position = 5, DriverCode = "HAM", DriverFullName = "Lewis Hamilton", TeamName = "Ferrari", TeamColorHex = "#E80020" },
            new() { Position = 6, DriverCode = "RUS", DriverFullName = "George Russell", TeamName = "Mercedes", TeamColorHex = "#00D7B6" },
            new() { Position = 7, DriverCode = "PIA", DriverFullName = "Oscar Piastri", TeamName = "McLaren", TeamColorHex = "#F47600" },
            new() { Position = 8, DriverCode = "ALO", DriverFullName = "Fernando Alonso", TeamName = "Aston Martin", TeamColorHex = "#229971" },
            new() { Position = 9, DriverCode = "GAS", DriverFullName = "Pierre Gasly", TeamName = "Alpine", TeamColorHex = "#FF87BC" },
            new() { Position = 10, DriverCode = "TSU", DriverFullName = "Yuki Tsunoda", TeamName = "Racing Bulls", TeamColorHex = "#6692FF" },
            new() { Position = 11, DriverCode = "ALB", DriverFullName = "Alexander Albon", TeamName = "Williams", TeamColorHex = "#64C4FF" },
            new() { Position = 12, DriverCode = "SAI", DriverFullName = "Carlos Sainz", TeamName = "Williams", TeamColorHex = "#64C4FF" },
            new() { Position = 13, DriverCode = "STR", DriverFullName = "Lance Stroll", TeamName = "Aston Martin", TeamColorHex = "#229971" },
            new() { Position = 14, DriverCode = "HUL", DriverFullName = "Nico Hülkenberg", TeamName = "Sauber", TeamColorHex = "#52E252" },
            new() { Position = 15, DriverCode = "LAW", DriverFullName = "Liam Lawson", TeamName = "Racing Bulls", TeamColorHex = "#6692FF" },
            new() { Position = 16, DriverCode = "BEA", DriverFullName = "Oliver Bearman", TeamName = "Haas", TeamColorHex = "#B6BABD" },
            new() { Position = 17, DriverCode = "OCO", DriverFullName = "Esteban Ocon", TeamName = "Haas", TeamColorHex = "#B6BABD" },
            new() { Position = 18, DriverCode = "DOO", DriverFullName = "Jack Doohan", TeamName = "Alpine", TeamColorHex = "#FF87BC" },
            new() { Position = 19, DriverCode = "BOR", DriverFullName = "Gabriel Bortoleto", TeamName = "Sauber", TeamColorHex = "#52E252" },
            new() { Position = 20, DriverCode = "HAD", DriverFullName = "Isack Hadjar", TeamName = "Red Bull Racing", TeamColorHex = "#3671C6" }
        };

        public static List<F1DriverStanding> CreateDefaultStandingsDrivers() => new()
        {
            new() { Position = 1, DriverCode = "ANT", DriverFullName = "Andrea Kimi Antonelli", TeamName = "Mercedes", Points = "380 P", TeamColorHex = "#00D7B6" },
            new() { Position = 2, DriverCode = "VER", DriverFullName = "Max Verstappen", TeamName = "Red Bull Racing", Points = "261 P", TeamColorHex = "#3671C6" },
            new() { Position = 3, DriverCode = "HAM", DriverFullName = "Lewis Hamilton", TeamName = "Ferrari", Points = "259 P", TeamColorHex = "#E80020" },
            new() { Position = 4, DriverCode = "NOR", DriverFullName = "Lando Norris", TeamName = "McLaren", Points = "252 P", TeamColorHex = "#F47600" },
            new() { Position = 5, DriverCode = "LEC", DriverFullName = "Charles Leclerc", TeamName = "Ferrari", Points = "240 P", TeamColorHex = "#E80020" },
            new() { Position = 6, DriverCode = "PIA", DriverFullName = "Oscar Piastri", TeamName = "McLaren", Points = "215 P", TeamColorHex = "#F47600" },
            new() { Position = 7, DriverCode = "RUS", DriverFullName = "George Russell", TeamName = "Mercedes", Points = "192 P", TeamColorHex = "#00D7B6" },
            new() { Position = 8, DriverCode = "SAI", DriverFullName = "Carlos Sainz", TeamName = "Williams", Points = "120 P", TeamColorHex = "#64C4FF" },
            new() { Position = 9, DriverCode = "ALO", DriverFullName = "Fernando Alonso", TeamName = "Aston Martin", Points = "78 P", TeamColorHex = "#229971" },
            new() { Position = 10, DriverCode = "GAS", DriverFullName = "Pierre Gasly", TeamName = "Alpine", Points = "46 P", TeamColorHex = "#FF87BC" },
            new() { Position = 11, DriverCode = "TSU", DriverFullName = "Yuki Tsunoda", TeamName = "Racing Bulls", Points = "34 P", TeamColorHex = "#6692FF" },
            new() { Position = 12, DriverCode = "ALB", DriverFullName = "Alexander Albon", TeamName = "Williams", Points = "28 P", TeamColorHex = "#64C4FF" },
            new() { Position = 13, DriverCode = "HUL", DriverFullName = "Nico Hülkenberg", TeamName = "Sauber", Points = "22 P", TeamColorHex = "#52E252" },
            new() { Position = 14, DriverCode = "STR", DriverFullName = "Lance Stroll", TeamName = "Aston Martin", Points = "18 P", TeamColorHex = "#229971" },
            new() { Position = 15, DriverCode = "LAW", DriverFullName = "Liam Lawson", TeamName = "Racing Bulls", Points = "12 P", TeamColorHex = "#6692FF" },
            new() { Position = 16, DriverCode = "BEA", DriverFullName = "Oliver Bearman", TeamName = "Haas", Points = "8 P", TeamColorHex = "#B6BABD" },
            new() { Position = 17, DriverCode = "OCO", DriverFullName = "Esteban Ocon", TeamName = "Haas", Points = "6 P", TeamColorHex = "#B6BABD" },
            new() { Position = 18, DriverCode = "DOO", DriverFullName = "Jack Doohan", TeamName = "Alpine", Points = "2 P", TeamColorHex = "#FF87BC" },
            new() { Position = 19, DriverCode = "BOR", DriverFullName = "Gabriel Bortoleto", TeamName = "Sauber", Points = "0 P", TeamColorHex = "#52E252" },
            new() { Position = 20, DriverCode = "HAD", DriverFullName = "Isack Hadjar", TeamName = "Red Bull Racing", Points = "0 P", TeamColorHex = "#3671C6" }
        };

        public void Initialize()
        {
            _countdownTimer.Start();
            Task.Run(RefreshDataAsync);
        }

        public async Task RefreshDataAsync()
        {
            try
            {
                await FetchNextRaceAsync();
                await FetchDriverStandingsAsync();
                await FetchPracticeResultsAsync();
                _lastFetchTime = DateTime.UtcNow;
            }
            catch { }

            UpdateCountdownOnly();
        }

        private async Task FetchNextRaceAsync()
        {
            try
            {
                string json = await _http.GetStringAsync("https://api.jolpi.ca/ergast/f1/current/next.json");
                using var doc = JsonDocument.Parse(json);
                var races = doc.RootElement
                    .GetProperty("MRData")
                    .GetProperty("RaceTable")
                    .GetProperty("Races");

                if (races.GetArrayLength() > 0)
                {
                    var race = races[0];
                    string rawRaceName = race.TryGetProperty("raceName", out var rn) ? rn.GetString() ?? "Grand Prix" : "Grand Prix";
                    string rawCircuit = "";
                    string rawCountry = "";
                    string rawLocality = "";

                    if (race.TryGetProperty("Circuit", out var circuit))
                    {
                        rawCircuit = circuit.TryGetProperty("circuitName", out var cn) ? cn.GetString() ?? "" : "";
                        if (circuit.TryGetProperty("Location", out var loc))
                        {
                            if (loc.TryGetProperty("country", out var cty)) rawCountry = cty.GetString() ?? "";
                            if (loc.TryGetProperty("locality", out var lct)) rawLocality = lct.GetString() ?? "";
                        }
                    }

                    Country = LocalizeCountry(rawCountry);
                    NextRaceName = FormatGrandPrixName(rawRaceName, Country);
                    CircuitName = FormatCircuitDisplay(rawCircuit, rawLocality, Country);
                    CountryFlag = GetCountryFlag(rawCountry);

                    _sessions.Clear();

                    // Parse Weekend Sessions
                    ParseSession(race, "FirstPractice", "Practice 1 (FP1)", 60);
                    ParseSession(race, "SecondPractice", "Practice 2 (FP2)", 60);
                    ParseSession(race, "ThirdPractice", "Practice 3 (FP3)", 60);
                    ParseSession(race, "SprintShootout", "Sprint Shootout", 45);
                    ParseSession(race, "Sprint", "Sprint Race", 60);
                    ParseSession(race, "Qualifying", "Qualifying", 60);

                    // Parse Main Race
                    if (race.TryGetProperty("date", out var d))
                    {
                        string dateStr = d.GetString() ?? "";
                        string timeStr = race.TryGetProperty("time", out var t) ? t.GetString() ?? "12:00:00Z" : "12:00:00Z";
                        if (DateTime.TryParse($"{dateStr}T{timeStr}", out var dt))
                        {
                            RaceDateTimeUtc = dt.ToUniversalTime();
                            _sessions.Add(new F1SessionItem
                            {
                                Name = "Grand Prix Race",
                                StartTimeUtc = RaceDateTimeUtc,
                                EndTimeUtc = RaceDateTimeUtc.AddHours(2)
                            });
                        }
                    }

                    BuildWeekendSummaries();
                }
            }
            catch { }
        }

        private void ParseSession(JsonElement parent, string propName, string displayName, int durationMinutes)
        {
            if (parent.TryGetProperty(propName, out var elem))
            {
                string d = elem.TryGetProperty("date", out var pd) ? pd.GetString() ?? "" : "";
                string t = elem.TryGetProperty("time", out var pt) ? pt.GetString() ?? "12:00:00Z" : "12:00:00Z";
                if (DateTime.TryParse($"{d}T{t}", out var dt))
                {
                    var startUtc = dt.ToUniversalTime();
                    _sessions.Add(new F1SessionItem
                    {
                        Name = displayName,
                        StartTimeUtc = startUtc,
                        EndTimeUtc = startUtc.AddMinutes(durationMinutes)
                    });
                }
            }
        }

        private void BuildWeekendSummaries()
        {
            var nowLocal = DateTime.Now;
            var today = nowLocal.Date;
            var yesterday = today.AddDays(-1);
            var tomorrow = today.AddDays(1);

            var yestList = new List<string>();
            var todayList = new List<string>();
            var tomList = new List<string>();

            F1SessionItem? nextUpcoming = null;
            F1SessionItem? currentLive = null;
            F1SessionItem? latestTodayFinished = null;
            F1SessionItem? nextTodayUpcoming = null;
            F1SessionItem? latestYesterdayFinished = null;

            foreach (var s in _sessions)
            {
                var sLocal = s.StartTimeUtc.ToLocalTime();
                var sDate = sLocal.Date;

                if (s.IsLive)
                {
                    currentLive = s;
                }

                if (sDate == yesterday)
                {
                    yestList.Add(s.Name);
                    if (s.IsFinished) latestYesterdayFinished = s;
                }
                else if (sDate == today)
                {
                    string timeFormatted = sLocal.ToString("HH:mm");
                    string status = s.IsFinished ? "(Finished)" : (s.IsLive ? "🔴 LIVE" : timeFormatted);
                    todayList.Add($"{s.Name} {status}");

                    if (s.IsFinished) latestTodayFinished = s;
                    if (!s.IsFinished && !s.IsLive && nextTodayUpcoming == null && s.StartTimeUtc > DateTime.UtcNow)
                    {
                        nextTodayUpcoming = s;
                    }
                }
                else if (sDate == tomorrow)
                {
                    tomList.Add($"{s.Name} {sLocal:HH:mm}");
                }

                if (!s.IsFinished && !s.IsLive && nextUpcoming == null && s.StartTimeUtc > DateTime.UtcNow)
                {
                    nextUpcoming = s;
                }
            }

            IsLive = (currentLive != null);
            ActiveSessionName = currentLive?.Name ?? "";

            // Set TodaySessionResult
            if (currentLive != null)
            {
                HasTodaySessionResult = true;
                var source = (LatestFinishedSessionResult != null && LatestFinishedSessionResult.AllDrivers.Count > 0)
                    ? LatestFinishedSessionResult.AllDrivers
                    : CreateDefaultPracticeDrivers();

                TodaySessionResult = new F1SessionResult
                {
                    SessionName = currentLive.Name,
                    IsLive = true,
                    TopDrivers = source.Take(3).ToList(),
                    AllDrivers = source
                };
            }
            else if (latestTodayFinished != null)
            {
                HasTodaySessionResult = true;
                var source = (LatestFinishedSessionResult != null && LatestFinishedSessionResult.AllDrivers.Count > 0)
                    ? LatestFinishedSessionResult.AllDrivers
                    : CreateDefaultPracticeDrivers();

                TodaySessionResult = new F1SessionResult
                {
                    SessionName = latestTodayFinished.Name,
                    IsLive = false,
                    TopDrivers = source.Take(3).ToList(),
                    AllDrivers = source
                };
            }
            else
            {
                HasTodaySessionResult = false;
                TodaySessionResult = null;
            }

            // Next session countdown target
            if (currentLive != null)
            {
                NextSessionDateTimeUtc = currentLive.EndTimeUtc;
                NextSessionLabel = currentLive.Name.Contains("Qualifying", StringComparison.OrdinalIgnoreCase) ? "QUALIFYING:" :
                                   currentLive.Name.Contains("Practice", StringComparison.OrdinalIgnoreCase) ? "PRACTICE:" :
                                   currentLive.Name.Contains("Sprint", StringComparison.OrdinalIgnoreCase) ? "SPRINT:" : "SESSION:";
            }
            else if (nextUpcoming != null)
            {
                NextSessionDateTimeUtc = nextUpcoming.StartTimeUtc;
                NextSessionLabel = nextUpcoming.Name.Contains("Qualifying", StringComparison.OrdinalIgnoreCase) ? "QUALIFYING:" :
                                   nextUpcoming.Name.Contains("Practice", StringComparison.OrdinalIgnoreCase) ? "PRACTICE:" :
                                   nextUpcoming.Name.Contains("Sprint", StringComparison.OrdinalIgnoreCase) ? "SPRINT:" : "RACE IN:";
            }
            else
            {
                NextSessionDateTimeUtc = RaceDateTimeUtc;
                NextSessionLabel = "RACE IN:";
            }

            if (nextTodayUpcoming != null)
            {
                TodayUpcomingSessionTitle = nextTodayUpcoming.Name;
                TodayUpcomingSessionSub = $"Today • {nextTodayUpcoming.StartTimeUtc.ToLocalTime():HH:mm} (Track Time)";
                var uDiff = nextTodayUpcoming.StartTimeUtc - DateTime.UtcNow;
                TodayUpcomingCountdown = FormatDiff(uDiff);
            }
            else
            {
                TodayUpcomingSessionTitle = "";
                TodayUpcomingSessionSub = "";
                TodayUpcomingCountdown = "";
            }

            // Yesterday summary
            if (yestList.Count > 0)
                YesterdaySessionsSummary = $"🏁 Yesterday: {string.Join(" & ", yestList)} (Finished)";
            else
                YesterdaySessionsSummary = "🏁 Yesterday: Practice Sessions";

            // Today summary
            if (todayList.Count > 0)
                TodaySessionsSummary = $"⏱️ Today: {string.Join(" • ", todayList)}";
            else
                TodaySessionsSummary = "⏱️ Today: Track Preparations";

            // Tomorrow summary
            if (tomList.Count > 0)
                TomorrowSessionsSummary = $"🏆 Tomorrow: {string.Join(" • ", tomList)}";
            else
                TomorrowSessionsSummary = $"🏆 {RaceDateTimeUtc.ToLocalTime():dd MMM HH:mm} Grand Prix";
        }

        private async Task FetchDriverStandingsAsync()
        {
            try
            {
                string json = await _http.GetStringAsync("https://api.jolpi.ca/ergast/f1/current/driverstandings.json");
                using var doc = JsonDocument.Parse(json);
                var standingsLists = doc.RootElement
                    .GetProperty("MRData")
                    .GetProperty("StandingsTable")
                    .GetProperty("StandingsLists");

                if (standingsLists.GetArrayLength() > 0)
                {
                    var driverStandings = standingsLists[0].GetProperty("DriverStandings");
                    var list = new List<F1DriverStanding>();

                    int count = driverStandings.GetArrayLength();
                    for (int i = 0; i < count; i++)
                    {
                        var ds = driverStandings[i];
                        int pos = ds.TryGetProperty("position", out var p) && int.TryParse(p.GetString(), out int posInt) ? posInt : (i + 1);
                        string pts = ds.TryGetProperty("points", out var pt) ? pt.GetString() ?? "0" : "0";

                        string code = "";
                        string fullName = "";
                        if (ds.TryGetProperty("Driver", out var driver))
                        {
                            code = driver.TryGetProperty("code", out var cd) ? cd.GetString() ?? "" : "";
                            string fn = driver.TryGetProperty("givenName", out var g) ? g.GetString() ?? "" : "";
                            string ln = driver.TryGetProperty("familyName", out var f) ? f.GetString() ?? "" : "";
                            fullName = $"{fn} {ln}".Trim();
                            if (string.IsNullOrEmpty(code)) code = ln.Length >= 3 ? ln[..3].ToUpperInvariant() : ln.ToUpperInvariant();
                        }

                        string team = "";
                        if (ds.TryGetProperty("Constructors", out var constructors) && constructors.GetArrayLength() > 0)
                        {
                            team = constructors[0].TryGetProperty("name", out var tn) ? tn.GetString() ?? "" : "";
                        }

                        list.Add(new F1DriverStanding
                        {
                            Position = pos,
                            DriverCode = code,
                            DriverFullName = fullName,
                            TeamName = team,
                            TeamColorHex = GetTeamColor(team),
                            Points = pts
                        });
                    }

                    if (list.Count > 0)
                    {
                        AllDrivers = list;
                        TopDrivers = list.Take(3).ToList();
                    }
                }
            }
            catch { }
        }

        private void UpdateCountdownOnly()
        {
            if ((DateTime.UtcNow - _lastFetchTime).TotalMinutes > 20)
            {
                _ = RefreshDataAsync();
                return;
            }

            F1SessionItem? liveSession = null;
            F1SessionItem? nextUpcoming = null;
            F1SessionItem? nextTodayUpcoming = null;
            var todayDate = DateTime.Now.Date;

            foreach (var s in _sessions)
            {
                if (s.IsLive) liveSession = s;
                if (!s.IsFinished && !s.IsLive && nextUpcoming == null && s.StartTimeUtc > DateTime.UtcNow)
                {
                    nextUpcoming = s;
                }
                if (s.StartTimeUtc.ToLocalTime().Date == todayDate && !s.IsFinished && !s.IsLive && nextTodayUpcoming == null && s.StartTimeUtc > DateTime.UtcNow)
                {
                    nextTodayUpcoming = s;
                }
            }

            if (liveSession != null)
            {
                IsLive = true;
                ActiveSessionName = liveSession.Name;
                CountdownFormatted = "CANLI";
                TimeRemaining = TimeSpan.Zero;
                if (TodaySessionResult != null)
                {
                    TodaySessionResult.SessionName = liveSession.Name;
                    TodaySessionResult.IsLive = true;
                }
            }
            else
            {
                var targetUtc = nextUpcoming?.StartTimeUtc ?? RaceDateTimeUtc;
                var diff = targetUtc - DateTime.UtcNow;

                if (diff.TotalSeconds <= 0 && diff.TotalHours >= -2.5)
                {
                    IsLive = true;
                    ActiveSessionName = nextUpcoming?.Name ?? "Grand Prix";
                    CountdownFormatted = "CANLI";
                }
                else if (diff.TotalSeconds <= 0)
                {
                    IsLive = false;
                    CountdownFormatted = "TAMAMLANDI";
                }
                else
                {
                    IsLive = false;
                    TimeRemaining = diff;
                    CountdownFormatted = FormatDiff(diff);
                }
            }

            if (nextTodayUpcoming != null)
            {
                var uDiff = nextTodayUpcoming.StartTimeUtc - DateTime.UtcNow;
                TodayUpcomingCountdown = FormatDiff(uDiff);
            }

            // Also compute countdown specifically to the main race
            var raceDiff = RaceDateTimeUtc - DateTime.UtcNow;
            if (raceDiff.TotalSeconds <= 0 && raceDiff.TotalHours >= -2.5)
            {
                RaceCountdownFormatted = "CANLI";
            }
            else if (raceDiff.TotalSeconds <= 0)
            {
                RaceCountdownFormatted = "TAMAMLANDI";
            }
            else
            {
                RaceCountdownFormatted = FormatDiff(raceDiff);
            }

            F1DataUpdated?.Invoke(this, new F1DataEventArgs
            {
                NextRaceName = NextRaceName,
                CircuitName = CircuitName,
                Country = Country,
                CountryFlag = CountryFlag,
                RaceDateTimeUtc = RaceDateTimeUtc,
                NextSessionDateTimeUtc = NextSessionDateTimeUtc,
                NextSessionLabel = NextSessionLabel,
                IsLive = IsLive,
                ActiveSessionName = ActiveSessionName,
                TimeRemaining = TimeRemaining,
                CountdownFormatted = CountdownFormatted,
                RaceCountdownFormatted = RaceCountdownFormatted,
                YesterdaySessionsSummary = YesterdaySessionsSummary,
                TodaySessionsSummary = TodaySessionsSummary,
                TomorrowSessionsSummary = TomorrowSessionsSummary,
                TopDrivers = TopDrivers,
                AllDrivers = AllDrivers,
                LatestFinishedSessionResult = LatestFinishedSessionResult,
                TodaySessionResult = TodaySessionResult,
                HasTodaySessionResult = HasTodaySessionResult,
                TodayUpcomingSessionTitle = TodayUpcomingSessionTitle,
                TodayUpcomingSessionSub = TodayUpcomingSessionSub,
                TodayUpcomingCountdown = TodayUpcomingCountdown
            });
        }

        private static string FormatDiff(TimeSpan diff)
        {
            if (diff.TotalSeconds <= 0) return "READY";
            if (diff.Days > 0) return $"{diff.Days}D {diff.Hours:D2}H {diff.Minutes:D2}M";
            if (diff.Hours > 0) return $"{diff.Hours:D2}H {diff.Minutes:D2}M";
            return $"{Math.Max(1, diff.Minutes)} Minutes";
        }

        private static string LocalizeCountry(string country) => country.Trim();

        private static string FormatGrandPrixName(string raceName, string country)
        {
            if (raceName.Contains("Grand Prix", StringComparison.OrdinalIgnoreCase))
            {
                string baseName = raceName.Replace("Grand Prix", "").Trim();
                baseName = LocalizeCountry(baseName);
                return $"{baseName} Grand Prix";
            }
            return $"{country} Grand Prix";
        }

        private static string FormatCircuitDisplay(string circuit, string locality, string country)
        {
            locality = locality.Replace("Ã£", "ã").Replace("SÃ£o", "São");
            circuit = circuit.Replace("AutÃ³dromo", "Autódromo").Replace("JosÃ©", "José");
            if (string.IsNullOrWhiteSpace(locality)) return circuit;
            if (string.IsNullOrWhiteSpace(circuit)) return locality;
            string shortCircuit = circuit.Split('(')[0].Replace("Autódromo", "").Trim();
            if (string.IsNullOrWhiteSpace(shortCircuit)) shortCircuit = circuit;
            return $"{shortCircuit} • {locality}";
        }

        private static string GetCountryFlag(string country) => country.ToLowerInvariant() switch
        {
            "brazil" => "🇧🇷",
            "italy" => "🇮🇹",
            "united states" or "usa" => "🇺🇸",
            "united kingdom" or "great britain" => "🇬🇧",
            "spain" => "🇪🇸",
            "monaco" => "🇲🇨",
            "canada" => "🇨🇦",
            "australia" => "🇦🇺",
            "austria" => "🇦🇹",
            "netherlands" => "🇳🇱",
            "belgium" => "🇧🇪",
            "hungary" => "🇭🇺",
            "singapore" => "🇸🇬",
            "japan" => "🇯🇵",
            "qatar" => "🇶🇦",
            "mexico" => "🇲🇽",
            "bahrain" => "🇧🇭",
            "saudi arabia" => "🇸🇦",
            "azerbaijan" => "🇦🇿",
            "uae" or "united arab emirates" => "🇦🇪",
            "china" => "🇨🇳",
            _ => "🏎️"
        };

        private static string GetTeamColor(string team) => team.ToLowerInvariant() switch
        {
            var t when t.Contains("red bull") => "#3671C6",
            var t when t.Contains("ferrari") => "#E80020",
            var t when t.Contains("mercedes") => "#00D2BE",
            var t when t.Contains("mclaren") => "#FF8000",
            var t when t.Contains("aston martin") => "#229971",
            var t when t.Contains("alpine") => "#0093CC",
            var t when t.Contains("williams") => "#64C4FF",
            var t when t.Contains("rb") || t.Contains("alphatauri") || t.Contains("racing bulls") => "#6692FF",
            var t when t.Contains("sauber") || t.Contains("kick") || t.Contains("stake") => "#52E252",
            var t when t.Contains("haas") => "#B6BABD",
            _ => "#8E8E93"
        };

        private async Task FetchPracticeResultsAsync()
        {
            bool success = false;
            try
            {
                // 1. Fetch latest session from OpenF1
                string sessJson = await _http.GetStringAsync("https://api.openf1.org/v1/sessions?session_key=latest");
                using var sessDoc = JsonDocument.Parse(sessJson);
                if (sessDoc.RootElement.ValueKind == JsonValueKind.Array && sessDoc.RootElement.GetArrayLength() > 0)
                {
                    var sessEl = sessDoc.RootElement[0];
                    int sessionKey = sessEl.TryGetProperty("session_key", out var sk) ? sk.GetInt32() : 0;
                    string rawSessName = sessEl.TryGetProperty("session_name", out var sn) ? sn.GetString() ?? "" : "";
                    if (sessionKey > 0)
                    {
                        string sessionDisplay = LocalizeSessionName(rawSessName);

                        // 2. Fetch Drivers for this session
                        var driverDict = new Dictionary<int, (string code, string name, string team, string color)>();
                        try
                        {
                            string driversJson = await _http.GetStringAsync($"https://api.openf1.org/v1/drivers?session_key={sessionKey}");
                            using var drvDoc = JsonDocument.Parse(driversJson);
                            if (drvDoc.RootElement.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var d in drvDoc.RootElement.EnumerateArray())
                                {
                                    int num = d.TryGetProperty("driver_number", out var dn) ? dn.GetInt32() : 0;
                                    if (num <= 0) continue;

                                    string code = d.TryGetProperty("name_acronym", out var ac) ? ac.GetString() ?? "" : "";
                                    string fn = d.TryGetProperty("first_name", out var f) ? f.GetString() ?? "" : "";
                                    string ln = d.TryGetProperty("last_name", out var l) ? l.GetString() ?? "" : "";
                                    string fullName = $"{fn} {ln}".Trim();
                                    if (string.IsNullOrEmpty(code)) code = ln.Length >= 3 ? ln[..3].ToUpperInvariant() : ln.ToUpperInvariant();

                                    string team = d.TryGetProperty("team_name", out var tm) ? tm.GetString() ?? "" : "";
                                    string col = d.TryGetProperty("team_colour", out var cl) ? cl.GetString() ?? "" : "";
                                    if (!string.IsNullOrEmpty(col) && !col.StartsWith("#")) col = "#" + col;
                                    if (string.IsNullOrEmpty(col)) col = GetTeamColor(team);

                                    driverDict[num] = (code, fullName, team, col);
                                }
                            }
                        }
                        catch { }

                        // 3. Fetch Position data
                        var latestPositions = new Dictionary<int, int>();
                        try
                        {
                            string posJson = await _http.GetStringAsync($"https://api.openf1.org/v1/position?session_key={sessionKey}");
                            using var posDoc = JsonDocument.Parse(posJson);
                            if (posDoc.RootElement.ValueKind == JsonValueKind.Array)
                            {
                                foreach (var p in posDoc.RootElement.EnumerateArray())
                                {
                                    int num = p.TryGetProperty("driver_number", out var pdn) ? pdn.GetInt32() : 0;
                                    int pos = p.TryGetProperty("position", out var posVal) ? posVal.GetInt32() : 0;
                                    if (num > 0 && pos > 0)
                                    {
                                        latestPositions[num] = pos;
                                    }
                                }
                            }
                        }
                        catch { }

                        var sorted = new List<F1SessionResultItem>();
                        foreach (var kvp in latestPositions)
                        {
                            int num = kvp.Key;
                            int pos = kvp.Value;
                            if (driverDict.TryGetValue(num, out var info))
                            {
                                sorted.Add(new F1SessionResultItem
                                {
                                    Position = pos,
                                    DriverCode = info.code,
                                    DriverFullName = info.name,
                                    TeamName = info.team,
                                    TeamColorHex = info.color
                                });
                            }
                        }

                        sorted.Sort((a, b) => a.Position.CompareTo(b.Position));

                        if (sorted.Count > 0)
                        {
                            LatestFinishedSessionResult = new F1SessionResult
                            {
                                SessionName = sessionDisplay,
                                TopDrivers = sorted.Take(3).ToList(),
                                AllDrivers = sorted
                            };
                            success = true;
                        }
                    }
                }
            }
            catch { }

            // If OpenF1 was restricted or empty, fetch Jolpica Ergast qualifying
            if (!success)
            {
                success = await FetchQualifyingResultsAsync();
            }

            // If qualifying empty, fetch last race results
            if (!success)
            {
                success = await FetchLastRaceResultsAsync();
            }

            // Ensure fallback 20 drivers
            if (LatestFinishedSessionResult == null || LatestFinishedSessionResult.AllDrivers.Count == 0)
            {
                var def = CreateDefaultPracticeDrivers();
                LatestFinishedSessionResult = new F1SessionResult
                {
                    SessionName = "Qualifying",
                    TopDrivers = def.Take(3).ToList(),
                    AllDrivers = def
                };
            }
        }

        private async Task<bool> FetchQualifyingResultsAsync()
        {
            try
            {
                string json = await _http.GetStringAsync("https://api.jolpi.ca/ergast/f1/current/last/qualifying.json");
                using var doc = JsonDocument.Parse(json);
                var races = doc.RootElement.GetProperty("MRData").GetProperty("RaceTable").GetProperty("Races");
                if (races.GetArrayLength() == 0) return false;

                var race = races[0];
                if (!race.TryGetProperty("QualifyingResults", out var results) || results.GetArrayLength() == 0)
                    return false;

                var list = new List<F1SessionResultItem>();
                int posCounter = 1;
                foreach (var r in results.EnumerateArray())
                {
                    int pos = r.TryGetProperty("position", out var p) && int.TryParse(p.GetString(), out int pVal) ? pVal : posCounter;
                    string code = "";
                    string fullName = "";
                    if (r.TryGetProperty("Driver", out var drv))
                    {
                        code = drv.TryGetProperty("code", out var cd) ? cd.GetString() ?? "" : "";
                        string fn = drv.TryGetProperty("givenName", out var g) ? g.GetString() ?? "" : "";
                        string ln = drv.TryGetProperty("familyName", out var f) ? f.GetString() ?? "" : "";
                        fullName = $"{fn} {ln}".Trim();
                        if (string.IsNullOrEmpty(code)) code = ln.Length >= 3 ? ln[..3].ToUpperInvariant() : ln.ToUpperInvariant();
                    }

                    string team = "";
                    if (r.TryGetProperty("Constructor", out var con))
                    {
                        team = con.TryGetProperty("name", out var tn) ? tn.GetString() ?? "" : "";
                    }

                    list.Add(new F1SessionResultItem
                    {
                        Position = pos,
                        DriverCode = code,
                        DriverFullName = fullName,
                        TeamName = team,
                        TeamColorHex = GetTeamColor(team)
                    });
                    posCounter++;
                }

                if (list.Count > 0)
                {
                    LatestFinishedSessionResult = new F1SessionResult
                    {
                        SessionName = "Qualifying",
                        TopDrivers = list.Take(3).ToList(),
                        AllDrivers = list
                    };
                    return true;
                }
            }
            catch { }
            return false;
        }

        private async Task<bool> FetchLastRaceResultsAsync()
        {
            try
            {
                string json = await _http.GetStringAsync("https://api.jolpi.ca/ergast/f1/current/last/results.json");
                using var doc = JsonDocument.Parse(json);
                var races = doc.RootElement.GetProperty("MRData").GetProperty("RaceTable").GetProperty("Races");
                if (races.GetArrayLength() == 0) return false;

                var race = races[0];
                if (!race.TryGetProperty("Results", out var results) || results.GetArrayLength() == 0)
                    return false;

                var list = new List<F1SessionResultItem>();
                int posCounter = 1;
                foreach (var r in results.EnumerateArray())
                {
                    int pos = r.TryGetProperty("position", out var p) && int.TryParse(p.GetString(), out int pVal) ? pVal : posCounter;
                    string code = "";
                    string fullName = "";
                    if (r.TryGetProperty("Driver", out var drv))
                    {
                        code = drv.TryGetProperty("code", out var cd) ? cd.GetString() ?? "" : "";
                        string fn = drv.TryGetProperty("givenName", out var g) ? g.GetString() ?? "" : "";
                        string ln = drv.TryGetProperty("familyName", out var f) ? f.GetString() ?? "" : "";
                        fullName = $"{fn} {ln}".Trim();
                        if (string.IsNullOrEmpty(code)) code = ln.Length >= 3 ? ln[..3].ToUpperInvariant() : ln.ToUpperInvariant();
                    }

                    string team = "";
                    if (r.TryGetProperty("Constructor", out var con))
                    {
                        team = con.TryGetProperty("name", out var tn) ? tn.GetString() ?? "" : "";
                    }

                    list.Add(new F1SessionResultItem
                    {
                        Position = pos,
                        DriverCode = code,
                        DriverFullName = fullName,
                        TeamName = team,
                        TeamColorHex = GetTeamColor(team)
                    });
                    posCounter++;
                }

                if (list.Count > 0)
                {
                    LatestFinishedSessionResult = new F1SessionResult
                    {
                        SessionName = "Grand Prix",
                        TopDrivers = list.Take(3).ToList(),
                        AllDrivers = list
                    };
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static string LocalizeSessionName(string rawSessName) => rawSessName switch
        {
            "Practice 1" => "Practice 1 (FP1)",
            "Practice 2" => "Practice 2 (FP2)",
            "Practice 3" => "Practice 3 (FP3)",
            "Qualifying" => "Qualifying",
            "Sprint Shootout" => "Sprint Shootout",
            "Sprint" => "Sprint Race",
            "Race" => "Grand Prix Race",
            _ => rawSessName
        };
    }
}
