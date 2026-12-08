using DoeMapShare.Models;

namespace DoeMapShare.Models;

/// <summary>
/// Standardized tag vocabulary + automatic tag derivation from MapLayout.
/// Auto-tags (boss, fast, secret, keys, high-xp, large) are computed deterministically from game layout;
/// manual tags (chests, farm, speedrun, solo, coop, hard) are added by players or moderators.
/// </summary>
public static class MapTags
{
    public static readonly string[] FilterTags =
    {
        "ALL",
        "fast",
        "boss",
        "t3-chests",
        "chests",
        "farm",
        "secret",
        "keys",
        "high-xp",
        "large",
        "speedrun",
        "solo",
        "coop"
    };

    public static List<string> ComputeAutoTags(MapLayout? layout, int? chests = null, int? chestsT3 = null, string? gameMode = null)
    {
        var tags = new List<string>();
        if (layout != null)
        {
            if (layout.HasBoss) tags.Add("boss");
            bool isRaid = string.Equals(gameMode, "DungeonRaid", StringComparison.OrdinalIgnoreCase);
            bool isFast = isRaid
                ? (layout.MainPathCount > 0 && layout.MainPathCount <= 6)
                : (layout.MainPathCount > 0 && layout.MainPathCount <= 4 && (layout.Rooms == null || layout.Rooms.Count <= 7));
            if (isFast) tags.Add("fast");
            if (layout.SecretCount > 0) tags.Add("secret");
            if (layout.KeyCount > 0) tags.Add("keys");
            if (layout.XpBonus.HasValue && layout.XpBonus.Value >= 3000) tags.Add("high-xp");
            if (layout.Rooms != null && layout.Rooms.Count >= 10) tags.Add("large");
        }
        if (chestsT3.HasValue && chestsT3.Value >= 2) tags.Add("t3-chests");
        if (chests.HasValue && chests.Value >= 6) tags.Add("chests");
        return tags;
    }

    public static void EnsureAutoTags(MapEntry map)
    {
        var auto = ComputeAutoTags(map.Layout, map.Chests, map.ChestsT3, map.GameMode);
        if (auto.Count == 0 && (map.Tags == null || map.Tags.Count == 0)) return;

        var merged = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (map.Tags != null)
        {
            foreach (var t in map.Tags)
                if (!string.IsNullOrWhiteSpace(t)) merged.Add(t.Trim().ToLowerInvariant());
        }
        foreach (var t in auto) merged.Add(t);

        map.Tags = merged.Take(8).ToList();
    }
}
