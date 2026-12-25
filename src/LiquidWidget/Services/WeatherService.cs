using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using LiquidWidget.Controls;

namespace LiquidWidget.Services;

public sealed record WeatherResult(
    double Temperature,
    double Apparent,
    double High,
    double Low,
    double Humidity,
    double Wind,
    int Code,
    bool IsDay,
    double Latitude,
    double Longitude,
    string Label,
    double[] HourTemperatures,
    int[] HourCodes,
    string[] HourTimes,
    int Aqi = 0,
    string AqiLabel = "",
    double PrecipProbability = 0,
    double UvIndex = 0,
    double[]? HourPrecip = null,
    string Sunrise = "",
    string Sunset = "",
    double[]? MinutelyPrecip = null,
    string[]? MinutelyTimes = null);

/// <summary>
/// Open-Meteo（免密钥）天气：城市名先地理编码，再取当前/今日/未来几小时的温度与天气码。
/// 失败时返回 null，界面保留上一次快照并显示「更新失败」，不阻塞 UI。
/// </summary>
public sealed class WeatherService
{
    private static readonly HttpClient Client = CreateClient();
    private static readonly JsonDocumentOptions JsonOptions = new() { AllowTrailingCommas = true };

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(9) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("LiquidWidget/1.0");
        return client;
    }

    public async Task<WeatherResult?> FetchAsync(string city, double? latitude, double? longitude, CancellationToken token)
    {
        double lat, lon;
        string label = city.Trim();

        if (latitude is null || longitude is null || string.IsNullOrWhiteSpace(city))
        {
            if (string.IsNullOrWhiteSpace(city)) return null;
            var geo = await GeocodeAsync(label, token).ConfigureAwait(false);
            if (geo is null) return null;
            (lat, lon, label) = geo.Value;
        }
        else
        {
            lat = latitude.Value;
            lon = longitude.Value;
            if (string.IsNullOrWhiteSpace(label)) label = "当前位置";
        }

        var url = "https://api.open-meteo.com/v1/forecast"
                  + $"?latitude={lat.ToString("0.####", CultureInfo.InvariantCulture)}"
                  + $"&longitude={lon.ToString("0.####", CultureInfo.InvariantCulture)}"
                  + "&current=temperature_2m,relative_humidity_2m,apparent_temperature,is_day,weather_code,wind_speed_10m"
                   + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,uv_index_max,sunrise,sunset"
                   + "&hourly=temperature_2m,weather_code,precipitation_probability"
                   + "&minutely_15=precipitation"
                  + "&timezone=auto&forecast_days=2&wind_speed_unit=kmh";

        using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, JsonOptions, token).ConfigureAwait(false);

        var root = document.RootElement;
        if (!root.TryGetProperty("current", out var current)) return null;

        double temperature = GetDouble(current, "temperature_2m");
        double apparent = GetDouble(current, "apparent_temperature");
        double humidity = GetDouble(current, "relative_humidity_2m");
        double wind = GetDouble(current, "wind_speed_10m");
        int code = (int)GetDouble(current, "weather_code");
        bool isDay = GetDouble(current, "is_day") > 0.5;

        double high = temperature, low = temperature, precip = 0, uv = 0;
        string sunrise = "", sunset = "";
        if (root.TryGetProperty("daily", out var daily))
        {
            high = FirstDouble(daily, "temperature_2m_max", high);
            low = FirstDouble(daily, "temperature_2m_min", low);
            precip = FirstDouble(daily, "precipitation_probability_max", 0);
            uv = FirstDouble(daily, "uv_index_max", 0);
            sunrise = FirstString(daily, "sunrise");
            sunset = FirstString(daily, "sunset");
        }

        var (aqi, aqiLabel) = await FetchAqiAsync(lat, lon, token).ConfigureAwait(false);

        var hours = new List<double>();
        var hourCodes = new List<int>();
        var hourTimes = new List<string>();
        var hourPrecip = new List<double>();
        var minutelyPrecip = new List<double>();
        var minutelyTimes = new List<string>();
        if (root.TryGetProperty("minutely_15", out var minutely) &&
            minutely.TryGetProperty("precipitation", out var mins) &&
            minutely.TryGetProperty("time", out var minTimes))
        {
            int startMinute = 0;
            for (int i = 0; i < minTimes.GetArrayLength(); i++)
            {
                var text = minTimes[i].GetString();
                if (text is not null && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) && at >= DateTime.Now)
                {
                    startMinute = i;
                    break;
                }
            }
            for (int i = startMinute; i < Math.Min(startMinute + 4, mins.GetArrayLength()); i++)
            {
                minutelyPrecip.Add(mins[i].ValueKind == JsonValueKind.Number ? mins[i].GetDouble() : 0);
                minutelyTimes.Add(DateTime.TryParse(minTimes[i].GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                    ? at.ToString("HH:mm", CultureInfo.InvariantCulture)
                    : "");
            }
        }
        if (root.TryGetProperty("hourly", out var hourly)
            && hourly.TryGetProperty("time", out var times)
            && hourly.TryGetProperty("temperature_2m", out var temps)
            && hourly.TryGetProperty("weather_code", out var codes))
        {
            var now = DateTime.Now;
            int start = 0;
            for (int i = 0; i < times.GetArrayLength(); i++)
            {
                var text = times[i].GetString();
                if (text is not null && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at) && at >= now)
                {
                    start = i;
                    break;
                }
            }
            for (int i = start; i < Math.Min(start + 4, times.GetArrayLength()); i++)
            {
                hours.Add(temps[i].GetDouble());
                hourCodes.Add((int)codes[i].GetDouble());
                hourPrecip.Add(hourly.TryGetProperty("precipitation_probability", out var precipArray) && i < precipArray.GetArrayLength()
                    ? precipArray[i].GetDouble()
                    : 0);
                var text = times[i].GetString() ?? "";
                hourTimes.Add(DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.None, out var at)
                    ? at.ToString("HH时", CultureInfo.InvariantCulture)
                    : text);
            }
        }

        return new WeatherResult(
            temperature, apparent, high, low, humidity, wind, code, isDay,
            lat, lon, label,
            hours.ToArray(), hourCodes.ToArray(), hourTimes.ToArray(),
            aqi, aqiLabel, precip, uv,
            hourPrecip.ToArray(),
            ShortTime(sunrise),
            ShortTime(sunset),
            minutelyPrecip.ToArray(),
            minutelyTimes.ToArray());
    }

    private static async Task<(int Aqi, string Label)> FetchAqiAsync(double lat, double lon, CancellationToken token)
    {
        try
        {
            var url = "https://air-quality-api.open-meteo.com/v1/air-quality"
                      + $"?latitude={lat.ToString("0.####", CultureInfo.InvariantCulture)}"
                      + $"&longitude={lon.ToString("0.####", CultureInfo.InvariantCulture)}"
                      + "&current=us_aqi&timezone=auto";
            using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return (0, "");
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, JsonOptions, token).ConfigureAwait(false);
            if (!document.RootElement.TryGetProperty("current", out var current)) return (0, "");
            int aqi = (int)Math.Round(GetDouble(current, "us_aqi"));
            return (aqi, AqiLabelOf(aqi));
        }
        catch
        {
            return (0, "");
        }
    }

    private static string AqiLabelOf(int aqi) => aqi switch
    {
        <= 0 => "",
        <= 50 => "优",
        <= 100 => "良",
        <= 150 => "轻度",
        <= 200 => "中度",
        <= 300 => "重度",
        _ => "严重",
    };

    private static async Task<(double Lat, double Lon, string Label)?> GeocodeAsync(string city, CancellationToken token)
    {
        var url = "https://geocoding-api.open-meteo.com/v1/search"
                  + $"?name={Uri.EscapeDataString(city)}&count=1&language=zh&format=json";
        using var response = await Client.GetAsync(url, token).ConfigureAwait(false);
        if (!response.IsSuccessStatusCode) return null;
        await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
        using var document = await JsonDocument.ParseAsync(stream, JsonOptions, token).ConfigureAwait(false);
        if (!document.RootElement.TryGetProperty("results", out var results) || results.GetArrayLength() == 0)
            return null;

        var first = results[0];
        double lat = GetDouble(first, "latitude");
        double lon = GetDouble(first, "longitude");
        string name = first.TryGetProperty("name", out var n) ? n.GetString() ?? city : city;
        return (lat, lon, name);
    }

    /// <summary>按公网 IP 粗略定位城市（ipapi.co），不需要系统定位权限，也没有精确到街道。</summary>
    public async Task<(double Lat, double Lon, string City)?> LocateAsync(CancellationToken token)
    {
        try
        {
            using var response = await Client.GetAsync("https://ipapi.co/json/", token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(token).ConfigureAwait(false);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: token).ConfigureAwait(false);
            var root = document.RootElement;
            string city = root.TryGetProperty("city", out var c) ? c.GetString() ?? "" : "";
            double lat = root.TryGetProperty("latitude", out var la) && la.ValueKind == JsonValueKind.Number ? la.GetDouble() : 0;
            double lon = root.TryGetProperty("longitude", out var lo) && lo.ValueKind == JsonValueKind.Number ? lo.GetDouble() : 0;
            if (lat == 0 && lon == 0) return null;
            return (lat, lon, city.Length == 0 ? "当前位置" : city);
        }
        catch
        {
            return null;
        }
    }

    private static double GetDouble(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : 0;

    private static double FirstDouble(JsonElement element, string name, double fallback)
    {
        if (!element.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array || array.GetArrayLength() == 0)
            return fallback;
        return array[0].ValueKind == JsonValueKind.Number ? array[0].GetDouble() : fallback;
    }

    private static string FirstString(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var array) || array.ValueKind != JsonValueKind.Array || array.GetArrayLength() == 0)
            return "";
        return array[0].GetString() ?? "";
    }

    private static string ShortTime(string iso)
    {
        if (string.IsNullOrWhiteSpace(iso)) return "";
        int t = iso.IndexOf('T');
        return t > 0 && iso.Length >= t + 6 ? iso.Substring(t + 1, 5) : iso;
    }
}

/// <summary>WMO 天气码 → 中文说明与图标。</summary>
public static class WeatherCodes
{
    public static string Describe(int code) => code switch
    {
        0 => "晴",
        1 => "晴间多云",
        2 => "多云",
        3 => "阴",
        45 or 48 => "雾",
        51 or 53 or 55 => "毛毛雨",
        56 or 57 => "冻雨",
        61 => "小雨",
        63 => "中雨",
        65 => "大雨",
        66 or 67 => "冻雨",
        71 => "小雪",
        73 => "中雪",
        75 => "大雪",
        77 => "米雪",
        80 or 81 => "阵雨",
        82 => "强阵雨",
        85 or 86 => "阵雪",
        95 => "雷阵雨",
        96 or 99 => "雷雨冰雹",
        _ => "—",
    };

    public static IconKind Icon(int code, bool isDay) => code switch
    {
        0 => isDay ? IconKind.Sun : IconKind.Moon,
        1 or 2 => isDay ? IconKind.CloudSun : IconKind.Moon,
        3 => IconKind.Cloud,
        45 or 48 => IconKind.Fog,
        51 or 53 or 55 or 56 or 57 => IconKind.Drizzle,
        61 or 63 or 65 or 66 or 67 or 80 or 81 or 82 => IconKind.Rain,
        71 or 73 or 75 or 77 or 85 or 86 => IconKind.Snow,
        95 or 96 or 99 => IconKind.Thunder,
        _ => IconKind.CloudSun,
    };

    public static bool IsRainy(int code) => code is >= 51 and <= 67 or >= 80 and <= 82 or >= 95 and <= 99;
}
