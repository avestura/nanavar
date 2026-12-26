using System.Net.Http.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Nanavar.Core;

public sealed record Release([property: JsonPropertyName("tag_name")] string Tag);

public static class Releases
{
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    public static bool IsNewer(string tag, Version current)
        => Version.TryParse(tag.TrimStart('v', 'V'), out var remote) && remote > current;

    public static async Task<Uri?> CheckAsync(string repository, Version current)
    {
        if (!Regex.IsMatch(repository, @"^[\w.-]+/[\w.-]+$")) throw new InvalidDataException();
        using var request = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{repository}/releases/latest");
        request.Headers.UserAgent.ParseAdd($"Nanavar/{current}");
        using var response = await Client.SendAsync(request);
        if (response.StatusCode == System.Net.HttpStatusCode.NotFound) return null;
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<Release>() ?? throw new InvalidDataException();
        return IsNewer(result.Tag, current) ? new Uri($"https://github.com/{repository}/releases/latest") : null;
    }
}
