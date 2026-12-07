using System.Text.Json.Serialization;

namespace DoeMapShare.Models;

/// <summary>
/// Compact 2D top-down blueprint extracted from DungeonScanner.Dungeon (MapShellSlab + doors + room flags).
/// Designed for lightweight JSON storage in maps.json and crisp SVG rendering on GitHub Pages.
/// </summary>
public sealed class MapLayout
{
    [JsonPropertyName("xpBonus")]
    public int? XpBonus { get; set; }

    [JsonPropertyName("goldBonus")]
    public int? GoldBonus { get; set; }

    [JsonPropertyName("mainPathCount")]
    public int MainPathCount { get; set; }

    [JsonPropertyName("maxDepth")]
    public int MaxDepth { get; set; }

    [JsonPropertyName("hasBoss")]
    public bool HasBoss { get; set; }

    [JsonPropertyName("secretCount")]
    public int SecretCount { get; set; }

    [JsonPropertyName("keyCount")]
    public int KeyCount { get; set; }

    [JsonPropertyName("rooms")]
    public List<LayoutRoom> Rooms { get; set; } = new();

    [JsonPropertyName("doors")]
    public List<float[]> Doors { get; set; } = new();
}

public sealed class LayoutRoom
{
    [JsonPropertyName("i")]
    public int Index { get; set; }

    [JsonPropertyName("d")]
    public int Depth { get; set; }

    /// <summary>
    /// Role tag: start | boss | exit | key | secret | main | side
    /// </summary>
    [JsonPropertyName("role")]
    public string Role { get; set; } = "side";

    [JsonPropertyName("main")]
    public bool IsMainPath { get; set; }

    [JsonPropertyName("y")]
    public float Elevation { get; set; }

    /// <summary>
    /// Center [x, z] in world units (rounded to 1 decimal).
    /// </summary>
    [JsonPropertyName("c")]
    public float[] Center { get; set; } = Array.Empty<float>();

    /// <summary>
    /// One or more 2D polygons from MapShellSlab.outline (each polygon is [[x,z], ...]).
    /// </summary>
    [JsonPropertyName("polys")]
    public List<List<float[]>> Polygons { get; set; } = new();

    [JsonPropertyName("f")]
    public List<string>? Features { get; set; }
}
