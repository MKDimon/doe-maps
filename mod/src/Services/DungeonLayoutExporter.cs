using System.Collections;
using DoeMapShare.Models;
using Il2Cpp;
using MelonLoader;
using UnityEngine;

namespace DoeMapShare.Services;

/// <summary>
/// Extracts a compact 2D top-down SVG-ready blueprint (MapLayout) from an active DungeonScanner.Dungeon.
/// Uses the game's own MapShellSlab.outline polygons + room matrices + doorTransforms + enabledFeatures.
/// </summary>
public static class DungeonLayoutExporter
{
    public static DungeonScanner.Dungeon? CreateTempDungeon(string realmName, string modeName, int seed)
    {
        if (!DungeonGameBridge.TryParseRealm(realmName, out var realm) ||
            !DungeonGameBridge.TryParseGameMode(modeName, out var mode))
            return null;

        var scannerRealm = Enum.TryParse<DungeonScanner.ScannerRealm>(realm.ToString(), true, out var parsedSr)
            && parsedSr != DungeonScanner.ScannerRealm.Undefined
            ? parsedSr
            : DungeonScanner.ScannerRealm.Custom;

        var temp = new DungeonScanner.Dungeon(
            scannerRealm,
            false,
            seed,
            new Il2CppSystem.Collections.Generic.List<int>(),
            "",
            "",
            mode,
            Difficulty.Medium,
            GameManager.HazardLevel.None);
        temp.customRealm = realm;
        temp.difficultyTier = TierOverride.Tier_Default;
        return temp;
    }

    /// <summary>
    /// Fast synchronous lookup if the dungeon is already generated on the Hub scanner.
    /// </summary>
    public static MapLayout? TryExtractFromScanner(string realmName, string modeName, int seed)
    {
        try
        {
            var scanner = DungeonScanner.Instance;
            if (scanner == null) return null;

            DungeonScanner.Dungeon? dungeon = null;
            try { dungeon = scanner.FindDungeon(seed); } catch { }
            if (dungeon == null && scanner.selectedDungeon != null && scanner.selectedDungeon.seed == seed)
                dungeon = scanner.selectedDungeon;

            if (dungeon != null && dungeon.rooms != null && dungeon.rooms.Count > 0)
                return Extract(dungeon);
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] TryExtractFromScanner failed for seed {seed}: {ex.Message}");
        }
        return null;
    }

    /// <summary>
    /// Runs DungeonScanner.GenerateDungeonLayout(temp) properly as a Unity coroutine via MelonCoroutines.
    /// </summary>
    public static IEnumerator GenerateLayoutCoroutine(string realmName, string modeName, int seed, Action<MapLayout?> onDone)
    {
        var existing = TryExtractFromScanner(realmName, modeName, seed);
        if (existing != null)
        {
            onDone(existing);
            yield break;
        }

        var scanner = DungeonScanner.Instance;
        if (scanner == null)
        {
            onDone(null);
            yield break;
        }

        var temp = CreateTempDungeon(realmName, modeName, seed);
        if (temp == null)
        {
            onDone(null);
            yield break;
        }

        // Start the native IL2CPP coroutine on the scanner MonoBehaviour and wait until rooms populate or timeout
        scanner.StartCoroutine(scanner.GenerateDungeonLayout(temp));

        float elapsed = 0f;
        while ((temp.rooms == null || temp.rooms.Count == 0) && elapsed < 2.5f)
        {
            yield return null;
            elapsed += Time.unscaledDeltaTime;
        }

        // Give 1 extra frame for XPBonus/GoldBonus/doors finalization
        yield return null;

        MapLayout? layout = (temp.rooms != null && temp.rooms.Count > 0) ? Extract(temp) : null;
        onDone(layout);
    }

    public static MapLayout? Extract(DungeonScanner.Dungeon dungeon)
    {
        if (dungeon == null || dungeon.rooms == null || dungeon.rooms.Count == 0)
            return null;

        var layout = new MapLayout();

        try { layout.XpBonus = dungeon.XPBonus; } catch { }
        try { layout.GoldBonus = dungeon.GoldBonus; } catch { }

        for (int i = 0; i < dungeon.rooms.Count; i++)
        {
            var room = dungeon.rooms[i];
            if (room == null) continue;

            var features = new List<string>();
            if (room.enabledFeatures != null)
            {
                for (int f = 0; f < room.enabledFeatures.Count; f++)
                {
                    var feat = room.enabledFeatures[f];
                    if (feat != DungeonFeature.Undefined)
                        features.Add(feat.ToString());
                }
            }

            bool hasBoss = features.Contains(nameof(DungeonFeature.BossFightFeature));
            bool hasExit = features.Contains(nameof(DungeonFeature.DungeonRaidExit))
                || features.Contains(nameof(DungeonFeature.CrystalHuntExit))
                || features.Contains(nameof(DungeonFeature.TombExtractionExit));
            bool hasKey = room.IsKeyRoom || features.Contains(nameof(DungeonFeature.KeySpawn));

            string role = room.IsStartRoom ? "start"
                : hasBoss ? "boss"
                : hasExit ? "exit"
                : room.IsSecretRoom ? "secret"
                : hasKey ? "key"
                : room.IsMainPath ? "main"
                : "side";

            if (room.IsMainPath) layout.MainPathCount++;
            if (room.roomDepth > layout.MaxDepth) layout.MaxDepth = room.roomDepth;
            if (hasBoss) layout.HasBoss = true;
            if (room.IsSecretRoom) layout.SecretCount++;
            if (hasKey) layout.KeyCount++;

            var polys = ExtractRoomPolygons(room);
            var pos = room.Position;

            layout.Rooms.Add(new LayoutRoom
            {
                Index = room.roomIndex,
                Depth = room.roomDepth,
                Role = role,
                IsMainPath = room.IsMainPath,
                Elevation = Round1(pos.y),
                Center = new[] { Round1(pos.x), Round1(pos.z) },
                Polygons = polys,
                Features = features.Count > 0 ? features : null
            });
        }

        if (dungeon.doorTransforms != null)
        {
            for (int i = 0; i < dungeon.doorTransforms.Count; i++)
            {
                var m = dungeon.doorTransforms[i];
                var p = m.MultiplyPoint3x4(Vector3.zero);
                layout.Doors.Add(new[] { Round1(p.x), Round1(p.z) });
            }
        }

        return layout;
    }

    private static List<List<float[]>> ExtractRoomPolygons(DungeonRoom room)
    {
        var polys = new List<List<float[]>>();
        var matrix = room.Matrix;

        try
        {
            var slabs = room.def?.mapShellSlabs;
            if (slabs != null && slabs.Length > 0)
            {
                for (int s = 0; s < slabs.Length; s++)
                {
                    var slab = slabs[s];
                    if (slab == null || !slab.IsValid || slab.outline == null || slab.outline.Length < 3)
                        continue;

                    var poly = new List<float[]>(slab.outline.Length);
                    for (int p = 0; p < slab.outline.Length; p++)
                    {
                        var v2 = slab.outline[p];
                        var world = matrix.MultiplyPoint3x4(new Vector3(v2.x, slab.minY, v2.y));
                        poly.Add(new[] { Round1(world.x), Round1(world.z) });
                    }
                    polys.Add(poly);
                }
            }
        }
        catch
        {
            // Fallback to WorldBounds below
        }

        if (polys.Count == 0)
        {
            var b = room.WorldBounds;
            float minX = Round1(b.min.x), maxX = Round1(b.max.x);
            float minZ = Round1(b.min.z), maxZ = Round1(b.max.z);
            polys.Add(new List<float[]>
            {
                new[] { minX, minZ },
                new[] { maxX, minZ },
                new[] { maxX, maxZ },
                new[] { minX, maxZ }
            });
        }

        return polys;
    }

    private static float Round1(float v) => (float)Math.Round(v, 1);
}
