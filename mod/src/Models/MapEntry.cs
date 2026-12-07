using System.Text.Json.Serialization;

namespace DoeMapShare.Models;

public enum MapSource
{
    Catalog,
    Local,
    MySaved
}

public sealed class MapCatalogDocument
{
    [JsonPropertyName("schemaVersion")]
    public int SchemaVersion { get; set; } = 1;

    [JsonPropertyName("updatedAt")]
    public string UpdatedAt { get; set; } = "";

    [JsonPropertyName("maps")]
    public List<MapEntry> Maps { get; set; } = new();
}

public sealed class MapEntry
{
    [JsonPropertyName("id")]
    public string Id { get; set; } = "";

    [JsonPropertyName("title")]
    public string Title { get; set; } = "";

    [JsonPropertyName("titleRu")]
    public string? TitleRu { get; set; }

    [JsonPropertyName("description")]
    public string Description { get; set; } = "";

    [JsonPropertyName("descriptionRu")]
    public string? DescriptionRu { get; set; }

    [JsonPropertyName("author")]
    public string Author { get; set; } = "Unknown";

    [JsonPropertyName("realm")]
    public string Realm { get; set; } = "Underworld";

    [JsonPropertyName("gameMode")]
    public string GameMode { get; set; } = "DungeonRaid";

    [JsonPropertyName("seed")]
    public int Seed { get; set; }

    [JsonPropertyName("nameIDs")]
    public List<int>? NameIDs { get; set; }

    [JsonPropertyName("chests")]
    public int? Chests { get; set; }

    [JsonPropertyName("chestsT3")]
    public int? ChestsT3 { get; set; }

    [JsonPropertyName("keys")]
    public int? Keys { get; set; }

    [JsonPropertyName("enoughKeys")]
    public bool? EnoughKeys { get; set; }

    [JsonPropertyName("rooms")]
    public int? Rooms { get; set; }

    [JsonPropertyName("tags")]
    public List<string>? Tags { get; set; }

    [JsonPropertyName("gameVersion")]
    public string? GameVersion { get; set; }

    [JsonPropertyName("createdAt")]
    public string? CreatedAt { get; set; }

    [JsonPropertyName("layout")]
    public MapLayout? Layout { get; set; }

    [JsonIgnore]
    public MapSource Source { get; set; } = MapSource.Local;

    public string UniqueKey => $"{Realm.ToLowerInvariant()}|{GameMode.ToLowerInvariant()}|{Seed}";

    public string DisplayTitle(bool useRu) =>
        useRu && !string.IsNullOrWhiteSpace(TitleRu) ? TitleRu! : (string.IsNullOrWhiteSpace(Title) ? $"Seed {Seed}" : Title);

    public string DisplayDescription(bool useRu) =>
        useRu && !string.IsNullOrWhiteSpace(DescriptionRu) ? DescriptionRu! : (Description ?? "");

    public string ShortLabel(bool useRu = false)
    {
        string srcTag = Source switch
        {
            MapSource.Catalog => "[WEB]",
            MapSource.Local => "[LOC]",
            MapSource.MySaved => "[MY]",
            _ => ""
        };
        string chestStr = Chests.HasValue && Chests.Value > 0 ? $" | {Chests}c" : "";
        string title = DisplayTitle(useRu);
        if (title.Length > 26) title = title[..25] + "...";
        return $"{srcTag} {title} ({ShortRealm(Realm)}/{ShortMode(GameMode)}{chestStr})";
    }

    public static string ShortRealm(string realm) => realm.ToLowerInvariant() switch
    {
        "underworld" => "UW",
        "sandstorm" => "SS",
        "vilehalls" => "VH",
        "lavaforge" => "LF",
        "frostbound" => "FB",
        "stormgrave" => "SG",
        "crypts" => "CR",
        _ => realm.Length > 3 ? realm[..3].ToUpperInvariant() : realm.ToUpperInvariant()
    };

    public static string ShortMode(string mode) => mode.ToLowerInvariant() switch
    {
        "dungeonraid" => "Raid",
        "crystalhunt" => "Crys",
        "soulharvest" => "Soul",
        "challenge" => "Chal",
        "sandbox" => "Sand",
        "tombextraction" => "Tomb",
        _ => mode
    };
}
