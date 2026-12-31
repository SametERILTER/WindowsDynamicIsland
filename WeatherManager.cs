using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace WindowsDynamicIsland
{
    public class WeatherData
    {
        public double Temperature { get; set; } = 12.0;
        public double FeelsLike { get; set; } = 10.0;
        public int Humidity { get; set; } = 60;
        public double WindSpeed { get; set; } = 15.0;
        public string Condition { get; set; } = "Partly Cloudy";
        public string City { get; set; } = "Istanbul";
        public int WeatherCode { get; set; } = 2;
        public string IconSvgData { get; set; } = WeatherManager.SvgCloudSun;
        public string IconColorHex { get; set; } = "#FFD60A";
    }

    public static class WeatherManager
    {
        // Lucide Weather SVG Icons (Official SVG Path Data)
        public const string SvgSun = "M12 8a4 4 0 1 1 0 8 4 4 0 0 1 0-8z M12 2v2 M12 20v2 M4.93 4.93l1.41 1.41 M17.66 17.66l1.41 1.41 M2 12h2 M20 12h2 M6.34 17.66l-1.41 1.41 M19.07 4.93l-1.41 1.41";
        public const string SvgCloudSun = "M12 2v2 M4.93 4.93l1.41 1.41 M20 12h2 M19.07 4.93l-1.41 1.41 M15.947 12.65a4 4 0 0 0-5.925-4.128 M13 22H7a5 5 0 1 1 4.9-6H13a3 3 0 0 1 0 6Z";
        public const string SvgCloudy = "M17.5 12a1 1 0 1 1 0 9H9.006a7 7 0 1 1 6.702-9z M21.832 9A3 3 0 0 0 19 7h-2.207a5.5 5.5 0 0 0-10.72.61";
        public const string SvgRain = "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242 M16 14v6 M8 14v6 M12 16v6";
        public const string SvgSnow = "M4 14.899A7 7 0 1 1 15.71 8h1.79a4.5 4.5 0 0 1 2.5 8.242 M8 15h.01 M8 19h.01 M12 17h.01 M12 21h.01 M16 15h.01 M16 19h.01";

        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(6) };
        private static readonly DispatcherTimer _timer = new();
        private static double _lat = 41.01;
        private static double _lon = 28.97;
        private static string _city = "Istanbul";
        private static bool _locationResolved = false;

        public static WeatherData Current { get; private set; } = new();
        public static event EventHandler<WeatherData>? WeatherUpdated;

        static WeatherManager()
        {
            _timer.Interval = TimeSpan.FromMinutes(10);
            _timer.Tick += async (_, _) => await FetchWeatherAsync();
            _timer.Start();
        }

        public static async Task<WeatherData> FetchWeatherAsync()
        {
            try
            {
                // 1. Resolve Location via IP if not yet resolved
                if (!_locationResolved)
                {
                    try
                    {
                        string ipJson = await _http.GetStringAsync("http://ip-api.com/json");
                        using var ipDoc = JsonDocument.Parse(ipJson);
                        var ipRoot = ipDoc.RootElement;
                        if (ipRoot.TryGetProperty("status", out var st) && st.GetString() == "success")
                        {
                            if (ipRoot.TryGetProperty("lat", out var lt)) _lat = lt.GetDouble();
                            if (ipRoot.TryGetProperty("lon", out var ln)) _lon = ln.GetDouble();
                            if (ipRoot.TryGetProperty("city", out var ct)) _city = ct.GetString() ?? "Istanbul";
                            _locationResolved = true;
                        }
                    }
                    catch
                    {
                        // Fallback to default coordinates
                    }
                }

                // 2. Fetch Live Open-Meteo Weather with Cache-Buster
                long ts = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                string url = $"https://api.open-meteo.com/v1/forecast?latitude={_lat:F4}&longitude={_lon:F4}&current=temperature_2m,relative_humidity_2m,apparent_temperature,weather_code,wind_speed_10m&timezone=auto&_={ts}";
                string json = await _http.GetStringAsync(url);

                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.TryGetProperty("current", out var cur))
                {
                    double temp = cur.GetProperty("temperature_2m").GetDouble();
                    double feels = cur.GetProperty("apparent_temperature").GetDouble();
                    int hum = cur.GetProperty("relative_humidity_2m").GetInt32();
                    double wind = cur.GetProperty("wind_speed_10m").GetDouble();
                    int code = cur.GetProperty("weather_code").GetInt32();
                    string condition = GetConditionText(code);
                    var (iconData, iconColor) = GetWeatherVisuals(condition, code);

                    Current = new WeatherData
                    {
                        Temperature = Math.Round(temp, 1),
                        FeelsLike = Math.Round(feels, 1),
                        Humidity = hum,
                        WindSpeed = Math.Round(wind, 1),
                        WeatherCode = code,
                        Condition = condition,
                        City = _city,
                        IconSvgData = iconData,
                        IconColorHex = iconColor
                    };

                    WeatherUpdated?.Invoke(null, Current);
                }
            }
            catch
            {
                // Fallback to last known cache
            }

            return Current;
        }

        public static string GetConditionText(int code) => code switch
        {
            0 => "Clear Sky",
            1 => "Mainly Clear",
            2 => "Partly Cloudy",
            3 => "Overcast",
            45 or 48 => "Foggy",
            51 or 53 or 55 => "Light Drizzle",
            61 or 63 or 65 => "Rain",
            66 or 67 => "Freezing Rain",
            71 or 73 or 75 => "Snow",
            77 => "Snow Grains",
            80 or 81 or 82 => "Rain Showers",
            85 or 86 => "Snow Showers",
            95 => "Thunderstorm",
            96 or 99 => "Hail & Thunderstorm",
            _ => "Clear"
        };

        public static (string SvgData, string ColorHex) GetWeatherVisuals(string? conditionName, int code = -1)
        {
            string cond = (conditionName ?? string.Empty).Trim().ToLowerInvariant();

            // 1. Snow
            if (cond.Contains("snow") || cond.Contains("hail") || cond.Contains("blizzard") || cond.Contains("kar") || cond.Contains("dolu") ||
                code is 71 or 73 or 75 or 77 or 85 or 86)
            {
                return (SvgSnow, "#E5E5EA");
            }

            // 2. Rain
            if (cond.Contains("rain") || cond.Contains("drizzle") || cond.Contains("shower") || cond.Contains("thunder") ||
                code is 51 or 53 or 55 or 61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 or 95 or 96 or 99)
            {
                return (SvgRain, "#0A84FF");
            }

            // 3. Partly Cloudy / Sun + Cloud
            if (cond.Contains("partly") || cond.Contains("scattered") ||
                code == 2)
            {
                return (SvgCloudSun, "#FFD60A");
            }

            // 4. Cloudy / Overcast / Fog
            if (cond.Contains("cloud") || cond.Contains("overcast") || cond.Contains("fog") || cond.Contains("mist") || cond.Contains("haze") ||
                code is 3 or 45 or 48)
            {
                return (SvgCloudy, "#E5E5EA");
            }

            // 5. Sunny / Clear - Default
            return (SvgSun, "#FFD60A");
        }

        public static (string SvgData, string ColorHex) GetWeatherVisuals(int code)
        {
            string cond = GetConditionText(code);
            return GetWeatherVisuals(cond, code);
        }
    }
}
