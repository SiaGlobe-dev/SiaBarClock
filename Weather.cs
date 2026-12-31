/* MIT License · Copyright (c) 2026 Elena Me, SiaGlobe, SiaPLC. Source: http://siaplc.ru · Part of SIA GLOBE Ecosystem. · MANIFEST-CODE-MIT */
using System;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace BarClockAvalonia;

/// Погода «прямо сейчас» для левого поля часов.
public sealed record WeatherNow(
    string Temperature,   // +4°
    string Condition,     // Туман
    string Icon,          // fog
    string Range,         // 2…6°
    string Wind,          // Ю 4 м/с
    string City,          // Владивосток
    string Humidity,      // 93%
    string Updated)       // 06:52
{
    // Город на часах не пишем: он один и тот же всегда, а место нужно под влажность.
}

/// Погоду часам отдаёт SiaPogoda своим локальным API (127.0.0.1:48822/api/pogoda).
/// Сами часы в интернет не ходят: сеть — не их дело, и без SiaPogoda им всё равно нечего показать.
public static class WeatherFeed
{
    // Короткие ожидания: если SiaPogoda не запущена, ответ «нет данных» приходит за секунды.
    private const int ConnectMs = 2000;
    private const int TotalMs = 4000;

    private static HttpClient? _client;

    private static HttpClient Client => _client ??= Build();

    private static HttpClient Build()
    {
        var handler = new SocketsHttpHandler
        {
            ConnectTimeout = TimeSpan.FromMilliseconds(ConnectMs)
        };

        return new HttpClient(handler) { Timeout = TimeSpan.FromMilliseconds(TotalMs) };
    }

    /// Прочитать погоду. null — SiaPogoda не отвечает или данных ещё нет.
    public static async Task<WeatherNow?> LoadAsync(string baseUrl, CancellationToken token = default)
    {
        try
        {
            var url = baseUrl.TrimEnd('/') + "/api/pogoda";
            var text = await Client.GetStringAsync(url, token).ConfigureAwait(false);

            using var document = JsonDocument.Parse(text);
            var root = document.RootElement;

            if (!root.TryGetProperty("ok", out var ok) || ok.ValueKind != JsonValueKind.True) return null;
            if (!root.TryGetProperty("now", out var now) || now.ValueKind != JsonValueKind.Object) return null;

            var icon = Text(now, "icon");
            var temperature = Text(now, "temperature");
            if (string.IsNullOrWhiteSpace(temperature) || temperature == "—") return null;

            var wind = Text(now, "wind");
            var direction = Text(now, "wind_dir");
            if (!string.IsNullOrWhiteSpace(direction) && !string.IsNullOrWhiteSpace(wind))
                wind = direction + " " + wind;

            return new WeatherNow(
                temperature,
                Condition(icon, Text(now, "description")),
                icon,
                Range(root),
                wind,
                Text(root, "city"),
                Text(now, "humidity"),
                Text(root, "updated"));
        }
        catch
        {
            // SiaPogoda не запущена или ответила не по-нашему — часы просто не показывают погоду.
            return null;
        }
    }

    /// Сегодняшний диапазон: в прогнозе «2…6 °C», на табло — «2…6°».
    private static string Range(JsonElement root)
    {
        if (!root.TryGetProperty("days", out var days) || days.ValueKind != JsonValueKind.Array) return "";
        if (days.GetArrayLength() == 0) return "";

        var first = days[0];
        if (first.ValueKind != JsonValueKind.Object) return "";

        var temp = Text(first, "temp").Replace(" °C", "°").Replace("°C", "°");
        return temp.Trim();
    }

    private static string Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? (value.GetString() ?? "").Trim()
            : "";

    /// Короткое слово для табло: «Переменная облачность» на полосе не поместится.
    private static string Condition(string icon, string description)
    {
        var shortName = icon switch
        {
            "clear" => "Ясно",
            "partly-cloudy" => "Малооблачно",
            "cloudy" => "Пасмурно",
            "overcast" => "Облачно",
            "rain-light" => "Дождь",
            "rain" => "Дождь",
            "rain-heavy" => "Ливень",
            "drizzle" => "Морось",
            "thunder" => "Гроза",
            "snow" => "Снег",
            "fog" => "Туман",
            "wind" => "Ветер",
            _ => ""
        };

        return shortName.Length > 0 ? shortName : (description.Length > 14 ? description[..14] : description);
    }
}
