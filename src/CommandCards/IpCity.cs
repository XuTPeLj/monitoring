using System.Net.Http;
using System.Text.Json;

namespace CommandCards;

internal static class IpCity
{
    private static readonly HttpClient Http = new() { Timeout = TimeSpan.FromSeconds(8) };

    public static async Task<string> LookupAsync(string ip)
    {
        var json = await Http.GetStringAsync(new Uri($"https://ipwho.is/{ip}"));
        return Describe(json);
    }

    public static string Describe(string json)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (root.TryGetProperty("success", out var success) && success.ValueKind == JsonValueKind.False)
        {
            var message = root.TryGetProperty("message", out var reason) ? reason.GetString() : null;
            return string.IsNullOrWhiteSpace(message) ? "Город не найден." : message;
        }

        var city = root.TryGetProperty("city", out var cityValue) ? cityValue.GetString() : null;
        var country = root.TryGetProperty("country", out var countryValue) ? countryValue.GetString() : null;
        if (string.IsNullOrWhiteSpace(city) && string.IsNullOrWhiteSpace(country))
            return "Город не найден.";
        if (string.IsNullOrWhiteSpace(country))
            return city!;
        if (string.IsNullOrWhiteSpace(city))
            return country;

        return city + ", " + country;
    }
}
