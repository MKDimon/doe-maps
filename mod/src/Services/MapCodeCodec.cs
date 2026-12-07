using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using DoeMapShare.Models;

namespace DoeMapShare.Services;

/// <summary>
/// Compact shareable code format: DOE1-&lt;base64url(json)&gt;
/// Allows sharing any saved dungeon in Discord/chat or GitHub Issues.
/// </summary>
public static class MapCodeCodec
{
    public const string Prefix = "DOE1-";

    private sealed class WirePayload
    {
        [JsonPropertyName("v")] public int Version { get; set; } = 1;
        [JsonPropertyName("r")] public string Realm { get; set; } = "";
        [JsonPropertyName("gm")] public string GameMode { get; set; } = "";
        [JsonPropertyName("s")] public int Seed { get; set; }
        [JsonPropertyName("n")] public List<int>? NameIDs { get; set; }
        [JsonPropertyName("t")] public string? Title { get; set; }
        [JsonPropertyName("a")] public string? Author { get; set; }
        [JsonPropertyName("c")] public int? Chests { get; set; }
        [JsonPropertyName("c3")] public int? ChestsT3 { get; set; }
        [JsonPropertyName("k")] public int? Keys { get; set; }
        [JsonPropertyName("ek")] public bool? EnoughKeys { get; set; }
        [JsonPropertyName("d")] public string? Description { get; set; }
        [JsonPropertyName("g")] public List<string>? Tags { get; set; }
    }

    private static readonly JsonSerializerOptions CompactJson = new()
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        WriteIndented = false
    };

    public static string Encode(MapEntry map)
    {
        var payload = new WirePayload
        {
            Version = 1,
            Realm = map.Realm,
            GameMode = map.GameMode,
            Seed = map.Seed,
            NameIDs = map.NameIDs is { Count: > 0 } ? map.NameIDs : null,
            Title = string.IsNullOrWhiteSpace(map.Title) ? null : map.Title.Trim(),
            Author = string.IsNullOrWhiteSpace(map.Author) || map.Author == "Unknown" ? null : map.Author.Trim(),
            Chests = map.Chests,
            ChestsT3 = map.ChestsT3,
            Keys = map.Keys,
            EnoughKeys = map.EnoughKeys,
            Description = string.IsNullOrWhiteSpace(map.Description) ? null : map.Description.Trim(),
            Tags = map.Tags is { Count: > 0 } ? map.Tags : null
        };

        byte[] bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload, CompactJson));
        string b64 = Convert.ToBase64String(bytes)
            .TrimEnd('=')
            .Replace('+', '-')
            .Replace('/', '_');
        return Prefix + b64;
    }

    public static bool TryDecode(string? input, out MapEntry? map, out string error)
    {
        map = null;
        error = "";

        if (string.IsNullOrWhiteSpace(input))
        {
            error = "Clipboard is empty.";
            return false;
        }

        string trimmed = input.Trim();
        int idx = trimmed.IndexOf(Prefix, StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            error = $"Code must start with '{Prefix}'.";
            return false;
        }

        // Extract token until whitespace
        string tail = trimmed[(idx + Prefix.Length)..];
        int ws = tail.IndexOfAny(new[] { ' ', '\t', '\r', '\n' });
        if (ws >= 0) tail = tail[..ws];

        try
        {
            string b64 = tail.Replace('-', '+').Replace('_', '/');
            int mod = b64.Length % 4;
            if (mod == 2) b64 += "==";
            else if (mod == 3) b64 += "=";
            else if (mod == 1)
            {
                error = "Invalid base64url length.";
                return false;
            }

            string json = Encoding.UTF8.GetString(Convert.FromBase64String(b64));
            var payload = JsonSerializer.Deserialize<WirePayload>(json);
            if (payload == null)
            {
                error = "Could not parse map payload.";
                return false;
            }

            if (string.IsNullOrWhiteSpace(payload.Realm) || string.IsNullOrWhiteSpace(payload.GameMode))
            {
                error = "Missing realm or gameMode in code.";
                return false;
            }

            map = new MapEntry
            {
                Id = $"code-{payload.Seed}",
                Title = string.IsNullOrWhiteSpace(payload.Title) ? $"{payload.Realm} #{payload.Seed}" : payload.Title,
                Description = payload.Description ?? "Imported via share code",
                Author = string.IsNullOrWhiteSpace(payload.Author) ? "Shared" : payload.Author,
                Realm = payload.Realm,
                GameMode = payload.GameMode,
                Seed = payload.Seed,
                NameIDs = payload.NameIDs,
                Chests = payload.Chests,
                ChestsT3 = payload.ChestsT3,
                Keys = payload.Keys,
                EnoughKeys = payload.EnoughKeys,
                Tags = payload.Tags,
                CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                Source = MapSource.Local
            };
            return true;
        }
        catch (Exception ex)
        {
            error = $"Decode error: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// If CatalogUrl points to raw.githubusercontent.com/{owner}/{repo}/..., builds a prefilled GitHub Issue URL.
    /// </summary>
    public static string? BuildGitHubSubmitUrl(string catalogUrl, MapEntry map, string? compactLayoutJson = null)
    {
        if (string.IsNullOrWhiteSpace(catalogUrl)) return null;
        var m = Regex.Match(catalogUrl, @"raw\.githubusercontent\.com/([^/]+)/([^/]+)/", RegexOptions.IgnoreCase);
        if (!m.Success) return null;

        string owner = m.Groups[1].Value;
        string repo = m.Groups[2].Value;
        string code = Encode(map);
        string issueTitle = Uri.EscapeDataString($"[Map] {map.Title} ({map.Realm} / {map.GameMode})");
        string mapTitle = Uri.EscapeDataString(string.IsNullOrWhiteSpace(map.Title) ? $"{map.Realm} #{map.Seed}" : map.Title);
        string codeEsc = Uri.EscapeDataString(code);
        string descEsc = Uri.EscapeDataString(map.Description ?? "");
        string chestsEsc = map.Chests.HasValue ? Uri.EscapeDataString(map.Chests.Value.ToString()) : "";
        string chestsT3Esc = map.ChestsT3.HasValue ? Uri.EscapeDataString(map.ChestsT3.Value.ToString()) : "";
        int? keyVal = map.Keys ?? map.Layout?.KeyCount;
        string keysEsc = keyVal.HasValue && keyVal.Value > 0 ? Uri.EscapeDataString(keyVal.Value.ToString()) : "";
        string tagsEsc = map.Tags is { Count: > 0 } ? Uri.EscapeDataString(string.Join(", ", map.Tags)) : "";

        string url = $"https://github.com/{owner}/{repo}/issues/new?template=submit-map.yml" +
                     $"&title={issueTitle}&map_code={codeEsc}&title_field={mapTitle}";
        if (!string.IsNullOrEmpty(chestsEsc)) url += $"&chests={chestsEsc}";
        if (!string.IsNullOrEmpty(chestsT3Esc)) url += $"&chests_t3={chestsT3Esc}";
        if (!string.IsNullOrEmpty(keysEsc)) url += $"&keys={keysEsc}";
        if (!string.IsNullOrEmpty(tagsEsc)) url += $"&tags={tagsEsc}";
        if (!string.IsNullOrEmpty(descEsc)) url += $"&description={descEsc}";

        // Attach compact 2D layout directly in URL when it fits safely under GitHub's ~7500 char URL limit
        if (!string.IsNullOrWhiteSpace(compactLayoutJson))
        {
            string layoutEsc = Uri.EscapeDataString(compactLayoutJson);
            if (url.Length + layoutEsc.Length + 16 < 7200)
                url += $"&layout_json={layoutEsc}";
        }

        return url;
    }
}
