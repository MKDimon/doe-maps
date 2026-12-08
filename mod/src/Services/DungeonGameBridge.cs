using System.Collections;
using System.Diagnostics;
using System.Text.Json;
using DoeMapShare.Models;
using Il2Cpp;
using Il2CppOthergate.Biome;
using MelonLoader;
using UnityEngine;

namespace DoeMapShare.Services;

/// <summary>
/// Safe IL2CPP bridge to Dungeons of Eternity's PlayerProfile, DungeonScanner, and SavedDungeonConsole.
/// </summary>
public static class DungeonGameBridge
{
    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        WriteIndented = true
    };

    public static bool TryParseRealm(string realmName, out Realm realm)
    {
        if (Enum.TryParse(realmName, ignoreCase: true, out realm) && realm != Realm.Undefined)
            return true;
        realm = Realm.Underworld;
        return false;
    }

    public static bool TryParseGameMode(string modeName, out GameMode mode)
    {
        if (Enum.TryParse(modeName, ignoreCase: true, out mode) && mode != GameMode.Undefined)
            return true;
        mode = GameMode.DungeonRaid;
        return false;
    }

    public static List<MapEntry> GetMySavedDungeons()
    {
        var result = new List<MapEntry>();
        try
        {
            var saved = PlayerProfile.GetSavedDungeons();
            if (saved == null) return result;

            for (int i = 0; i < saved.Count; i++)
            {
                var sd = saved[i];
                if (sd == null) continue;

                var nameIds = new List<int>();
                if (sd.nameIDs != null)
                {
                    for (int j = 0; j < sd.nameIDs.Count; j++)
                        nameIds.Add(sd.nameIDs[j]);
                }

                string displayName = $"Saved #{sd.seed}";
                try
                {
                    var preview = DungeonScanner.PreviewMission(sd.realm, sd.gameMode, sd.seed, 0);
                    if (preview != null && !string.IsNullOrWhiteSpace(preview.displayName))
                        displayName = preview.displayName;
                }
                catch
                {
                    // PreviewMission may not be ready outside hub
                }

                result.Add(new MapEntry
                {
                    Id = $"my-{sd.seed}",
                    Title = displayName,
                    Description = $"Your saved dungeon ({sd.date})",
                    Author = "You",
                    Realm = sd.realm.ToString(),
                    GameMode = sd.gameMode.ToString(),
                    Seed = sd.seed,
                    NameIDs = nameIds.Count > 0 ? nameIds : null,
                    CreatedAt = sd.date ?? "",
                    Source = MapSource.MySaved
                });
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] GetMySavedDungeons failed: {ex.Message}");
        }

        return result;
    }

    public static bool SaveMapToMyDungeons(MapEntry map, SavedDungeonConsole? console, out string status)
    {
        if (!TryParseRealm(map.Realm, out var realm))
        {
            status = $"Unknown realm: {map.Realm}";
            return false;
        }
        if (!TryParseGameMode(map.GameMode, out var gameMode))
        {
            status = $"Unknown game mode: {map.GameMode}";
            return false;
        }

        try
        {
            var list = PlayerProfile.GetSavedDungeons() ?? new Il2CppSystem.Collections.Generic.List<DungeonScanner.SavedDungeon>();

            for (int i = 0; i < list.Count; i++)
            {
                var existing = list[i];
                if (existing != null && existing.seed == map.Seed && existing.realm == realm && existing.gameMode == gameMode)
                {
                    status = "Already in your Saved Dungeons!";
                    return false;
                }
            }

            var il2cppNameIds = BuildNameIds(map, realm, gameMode);

            var sd = new DungeonScanner.SavedDungeon
            {
                realm = realm,
                gameMode = gameMode,
                seed = map.Seed,
                date = DungeonScanner.SavedDungeon.GetDateString(),
                nameIDs = il2cppNameIds
            };

            list.Add(sd);
            PlayerProfile.SetSavedDungeons(list);
            PlayerProfile.SavePlayerProfile(true, null, null);

            if (console != null)
            {
                try
                {
                    console.OnPlayerDataReady();
                }
                catch (Exception ex)
                {
                    MelonLogger.Warning($"[DoeMapShare] Console refresh warning: {ex.Message}");
                }
            }

            status = $"Saved '{map.Title}' to My Dungeons!";
            MelonLogger.Msg($"[DoeMapShare] {status} (seed={map.Seed}, realm={realm}, mode={gameMode})");
            return true;
        }
        catch (Exception ex)
        {
            status = $"Save failed: {ex.Message}";
            MelonLogger.Error($"[DoeMapShare] {status}");
            return false;
        }
    }

    public static bool LaunchMap(MapEntry map, SavedDungeonConsole? console, out string status)
    {
        if (!TryParseRealm(map.Realm, out var realm))
        {
            status = $"Unknown realm: {map.Realm}";
            return false;
        }
        if (!TryParseGameMode(map.GameMode, out var gameMode))
        {
            status = $"Unknown game mode: {map.GameMode}";
            return false;
        }

        try
        {
            var scanner = console != null && console.dungeonScanner != null
                ? console.dungeonScanner
                : DungeonScanner.Instance;

            if (scanner == null)
            {
                status = "DungeonScanner not found (are you in the Hub?)";
                return false;
            }

            var il2cppNameIds = BuildNameIds(map, realm, gameMode);
            string displayName = string.IsNullOrWhiteSpace(map.Title) ? "" : map.Title;

            // AddCustomMission populates the holographic table and selects the custom dungeon
            scanner.AddCustomMission(
                realm,
                gameMode,
                map.Seed,
                Difficulty.Undefined,
                GameManager.HazardLevel.None,
                true,
                il2cppNameIds,
                displayName,
                TierOverride.Tier_Default);

            status = $"Loaded on scanner: {map.Title} ({realm}/{gameMode})";
            MelonLogger.Msg($"[DoeMapShare] Launched custom mission: seed={map.Seed}, realm={realm}, mode={gameMode}, title='{displayName}'");
            return true;
        }
        catch (Exception ex)
        {
            status = $"Launch failed: {ex.Message}";
            MelonLogger.Error($"[DoeMapShare] {status}");
            return false;
        }
    }

    public static string CopyShareCode(MapEntry map)
    {
        string code = MapCodeCodec.Encode(map);
        try
        {
            GUIUtility.systemCopyBuffer = code;
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] Clipboard write warning: {ex.Message}");
        }

        try
        {
            Directory.CreateDirectory(ModConfig.DataDir);
            string? issueUrl = MapCodeCodec.BuildGitHubSubmitUrl(ModConfig.CatalogUrl.Value, map);
            string content = issueUrl != null
                ? $"Map: {map.Title} ({map.Realm} / {map.GameMode}, seed {map.Seed})\nShare Code:\n{code}\n\nSubmit to GitHub Catalog:\n{issueUrl}\n"
                : $"Map: {map.Title} ({map.Realm} / {map.GameMode}, seed {map.Seed})\nShare Code:\n{code}\n";
            File.WriteAllText(ModConfig.LastSharedCodePath, content);

            // Also attach extracted 2D blueprint layout (if loaded on scanner) and save full JSON entry for maps.json
            map.Layout ??= DungeonLayoutExporter.TryExtractFromScanner(map.Realm, map.GameMode, map.Seed);
            if (map.Layout != null && (!map.Rooms.HasValue || map.Rooms == 0))
                map.Rooms = map.Layout.Rooms.Count;
            MapTags.EnsureAutoTags(map);

            File.WriteAllText(ModConfig.LastSharedMapJsonPath, JsonSerializer.Serialize(map, JsonOpts));
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] Could not write LastSharedCode.txt: {ex.Message}");
        }

        return code;
    }

    public static bool OpenUploadInBrowser(MapEntry map, out string status)
    {
        try
        {
            map.Layout ??= DungeonLayoutExporter.TryExtractFromScanner(map.Realm, map.GameMode, map.Seed);
            if (map.Layout != null && (!map.Rooms.HasValue || map.Rooms == 0))
                map.Rooms = map.Layout.Rooms.Count;

            string code = CopyShareCode(map);
            string? compactLayout = map.Layout != null
                ? JsonSerializer.Serialize(map.Layout, new JsonSerializerOptions { WriteIndented = false })
                : null;

            string? url = MapCodeCodec.BuildGitHubSubmitUrl(ModConfig.CatalogUrl.Value, map, compactLayout);
            if (string.IsNullOrEmpty(url))
            {
                status = "CatalogUrl is not a GitHub raw URL (code copied).";
                return false;
            }

            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            status = url.Contains("layout_json=")
                ? "Opened GitHub form (code + 2D layout prefilled)!"
                : "Opened GitHub form (code prefilled; layout in LastSharedMap.json)";
            MelonLogger.Msg($"[DoeMapShare] Opened GitHub upload form for '{map.Title}' (seed={map.Seed}, code={code[..Math.Min(20, code.Length)]}...)");
            return true;
        }
        catch (Exception ex)
        {
            status = $"Upload open failed: {ex.Message}";
            MelonLogger.Error($"[DoeMapShare] {status}");
            return false;
        }
    }

    public static string GetClipboardText()
    {
        try
        {
            return GUIUtility.systemCopyBuffer ?? "";
        }
        catch
        {
            return "";
        }
    }

    public static int ExportAllMySavedDungeons()
    {
        var all = new List<MapEntry>();
        all.AddRange(GetMySavedDungeons());

        // Also include live dungeons currently generated on the Hub DungeonScanner (useful when player has 0 saved dungeons)
        try
        {
            var scanner = DungeonScanner.Instance;
            if (scanner != null && scanner.dungeonData != null)
            {
                for (int i = 0; i < scanner.dungeonData.Count; i++)
                {
                    var d = scanner.dungeonData[i];
                    if (d == null) continue;
                    var realm = d.GetDungeonRealm();
                    if (realm == Realm.Undefined) realm = d.customRealm;
                    var entry = new MapEntry
                    {
                        Id = $"hub-{d.seed}",
                        Title = string.IsNullOrWhiteSpace(d.name) ? $"{realm} #{d.seed}" : d.name,
                        Description = $"Exported from Hub scanner ({d.difficulty}, {d.hazardLevel})",
                        Author = "HubScanner",
                        Realm = realm.ToString(),
                        GameMode = d.gameMode.ToString(),
                        Seed = d.seed,
                        CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                        Source = MapSource.Local,
                        Layout = DungeonLayoutExporter.Extract(d)
                    };
                    if (entry.Layout != null) entry.Rooms = entry.Layout.Rooms.Count;
                    if (!all.Any(x => x.UniqueKey == entry.UniqueKey))
                        all.Add(entry);
                }
            }
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] Hub scanner export warning: {ex.Message}");
        }

        Directory.CreateDirectory(ModConfig.DataDir);

        foreach (var m in all)
        {
            m.Layout ??= DungeonLayoutExporter.TryExtractFromScanner(m.Realm, m.GameMode, m.Seed);
            if (m.Layout != null && (!m.Rooms.HasValue || m.Rooms == 0))
                m.Rooms = m.Layout.Rooms.Count;
        }

        var exportItems = all.Select(m => new
        {
            map = m,
            shareCode = MapCodeCodec.Encode(m)
        }).ToList();

        File.WriteAllText(ModConfig.ExportedMapsPath, JsonSerializer.Serialize(exportItems, JsonOpts));
        MelonLogger.Msg($"[DoeMapShare] Exported {all.Count} dungeons (saved + hub) to {ModConfig.ExportedMapsPath}");
        return all.Count;
    }

    private static bool _isBatchRebuilding;

    /// <summary>
    /// Batch-rebuilds 2D layouts for every map in BatchSeeds.json / catalog_cache.json / LocalMaps.json
    /// asynchronously via MelonCoroutines so DungeonScanner.GenerateDungeonLayout (IEnumerator) runs natively.
    /// </summary>
    public static void StartRebuildCatalogLayoutsCoroutine()
    {
        if (_isBatchRebuilding)
        {
            MelonLogger.Warning("[DoeMapShare] [F11] Batch rebuild already in progress...");
            return;
        }
        MelonCoroutines.Start(RebuildCatalogLayoutsRoutine());
    }

    private static IEnumerator RebuildCatalogLayoutsRoutine()
    {
        _isBatchRebuilding = true;
        try
        {
            string sourcePath = File.Exists(ModConfig.BatchSeedsPath)
                ? ModConfig.BatchSeedsPath
                : (File.Exists(ModConfig.CachePath) ? ModConfig.CachePath : ModConfig.LocalMapsPath);
            if (!File.Exists(sourcePath))
            {
                MelonLogger.Warning("[DoeMapShare] [F11] No source catalog file found.");
                yield break;
            }

            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true, WriteIndented = true };
            var doc = JsonSerializer.Deserialize<MapCatalogDocument>(File.ReadAllText(sourcePath), opts);
            if (doc?.Maps == null || doc.Maps.Count == 0)
            {
                MelonLogger.Warning("[DoeMapShare] [F11] Source catalog is empty.");
                yield break;
            }

            int total = doc.Maps.Count;
            MelonLogger.Msg($"[DoeMapShare] [F11] Starting batch layout generation for {total} maps from {Path.GetFileName(sourcePath)}...");

            var validMaps = new List<MapEntry>();
            for (int i = 0; i < doc.Maps.Count; i++)
            {
                var map = doc.Maps[i];
                MapLayout? fresh = null;
                yield return MelonCoroutines.Start(
                    DungeonLayoutExporter.GenerateLayoutCoroutine(map.Realm, map.GameMode, map.Seed, l => fresh = l));

                if (fresh != null && fresh.Rooms.Count > 0)
                {
                    map.Layout = fresh;
                    map.Rooms = fresh.Rooms.Count;

                    if (string.IsNullOrWhiteSpace(map.Title) || map.Title.StartsWith("Seed #"))
                    {
                        try
                        {
                            if (TryParseRealm(map.Realm, out var r) && TryParseGameMode(map.GameMode, out var gm))
                            {
                                var prev = DungeonScanner.PreviewMission(r, gm, map.Seed, 0);
                                if (prev != null && !string.IsNullOrWhiteSpace(prev.displayName))
                                    map.Title = prev.displayName;
                            }
                        }
                        catch { }
                    }

                    MapTags.EnsureAutoTags(map);
                    validMaps.Add(map);
                }

                if ((i + 1) % 10 == 0 || i + 1 == total)
                    MelonLogger.Msg($"[DoeMapShare] [F11] Progress: {i + 1}/{total} processed ({validMaps.Count} valid layouts)");
            }

            doc.Maps = validMaps;
            doc.UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd");
            Directory.CreateDirectory(ModConfig.DataDir);
            File.WriteAllText(ModConfig.RebuiltCatalogPath, JsonSerializer.Serialize(doc, opts));
            MelonLogger.Msg($"[DoeMapShare] [F11] DONE! Rebuilt {validMaps.Count}/{total} layouts -> {ModConfig.RebuiltCatalogPath}");
        }
        finally
        {
            _isBatchRebuilding = false;
        }
    }

    private static Il2CppSystem.Collections.Generic.List<int> BuildNameIds(MapEntry map, Realm realm, GameMode gameMode)
    {
        var list = new Il2CppSystem.Collections.Generic.List<int>();

        if (map.NameIDs is { Count: > 0 })
        {
            foreach (int id in map.NameIDs) list.Add(id);
            return list;
        }

        try
        {
            var preview = DungeonScanner.PreviewMission(realm, gameMode, map.Seed, 0);
            if (preview?.nameIDs != null && preview.nameIDs.Count > 0)
            {
                for (int i = 0; i < preview.nameIDs.Count; i++)
                    list.Add(preview.nameIDs[i]);
            }
        }
        catch
        {
            // Safe fallback: empty list
        }

        return list;
    }
}
