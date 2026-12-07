using System.Net.Http;
using System.Text.Json;
using DoeMapShare.Models;
using MelonLoader;

namespace DoeMapShare.Services;

public sealed class CatalogService
{
    private static readonly HttpClient Http = new()
    {
        Timeout = TimeSpan.FromSeconds(15)
    };

    private static readonly JsonSerializerOptions JsonOpts = new()
    {
        PropertyNameCaseInsensitive = true,
        WriteIndented = true
    };

    private readonly object _lock = new();
    private List<MapEntry> _catalogMaps = new();
    private List<MapEntry> _localMaps = new();

    public string LastStatus { get; private set; } = "Initializing...";
    public bool IsFetching { get; private set; }

    public event Action? OnCatalogUpdated;

    static CatalogService()
    {
        Http.DefaultRequestHeaders.UserAgent.ParseAdd("DoeMapShare-MelonMod/1.0");
    }

    public void Initialize()
    {
        EnsureLocalMapsFile();
        LoadLocalMaps();
        LoadCachedCatalog();
    }

    public void EnsureLocalMapsFile()
    {
        Directory.CreateDirectory(ModConfig.DataDir);
        if (File.Exists(ModConfig.LocalMapsPath)) return;

        var starter = new MapCatalogDocument
        {
            SchemaVersion = 1,
            UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            Maps = new List<MapEntry>
            {
                new()
                {
                    Id = "sample-underworld-raid",
                    Title = "Example: Underworld Raid",
                    Description = "Sample local map. Replace or add real maps via Paste Code or GitHub CatalogUrl in MelonPreferences.cfg.",
                    Author = "DoeMapShare",
                    Realm = "Underworld",
                    GameMode = "DungeonRaid",
                    Seed = 123456,
                    Chests = 4,
                    Tags = new List<string> { "sample" },
                    CreatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd")
                }
            }
        };

        File.WriteAllText(ModConfig.LocalMapsPath, JsonSerializer.Serialize(starter, JsonOpts));
    }

    public void LoadLocalMaps()
    {
        try
        {
            if (!File.Exists(ModConfig.LocalMapsPath)) return;
            string json = File.ReadAllText(ModConfig.LocalMapsPath);
            var doc = JsonSerializer.Deserialize<MapCatalogDocument>(json, JsonOpts);
            var list = doc?.Maps ?? new List<MapEntry>();
            foreach (var m in list)
            {
                m.Source = MapSource.Local;
                MapTags.EnsureAutoTags(m);
            }

            lock (_lock) _localMaps = list;
            LastStatus = $"Local: {list.Count}, Web: {_catalogMaps.Count}";
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[DoeMapShare] Failed to read LocalMaps.json: {ex.Message}");
            LastStatus = "LocalMaps.json parse error";
        }
    }

    public void LoadCachedCatalog()
    {
        try
        {
            if (!File.Exists(ModConfig.CachePath)) return;
            string json = File.ReadAllText(ModConfig.CachePath);
            var doc = JsonSerializer.Deserialize<MapCatalogDocument>(json, JsonOpts);
            var list = doc?.Maps ?? new List<MapEntry>();
            foreach (var m in list)
            {
                m.Source = MapSource.Catalog;
                MapTags.EnsureAutoTags(m);
            }

            lock (_lock) _catalogMaps = list;
            LastStatus = $"Cached Web: {list.Count}, Local: {_localMaps.Count}";
        }
        catch (Exception ex)
        {
            MelonLogger.Warning($"[DoeMapShare] Failed to read catalog cache: {ex.Message}");
        }
    }

    public void RefreshAsync(Action<Action> enqueueMainThread)
    {
        LoadLocalMaps();

        string url = ModConfig.CatalogUrl.Value?.Trim() ?? "";
        if (string.IsNullOrEmpty(url))
        {
            LastStatus = $"Local only ({_localMaps.Count} maps). Set CatalogUrl in MelonPreferences.cfg";
            enqueueMainThread(() => OnCatalogUpdated?.Invoke());
            return;
        }

        if (IsFetching) return;
        IsFetching = true;
        LastStatus = "Fetching GitHub catalog...";
        enqueueMainThread(() => OnCatalogUpdated?.Invoke());

        Task.Run(async () =>
        {
            try
            {
                string json = await Http.GetStringAsync(url);
                var doc = JsonSerializer.Deserialize<MapCatalogDocument>(json, JsonOpts);
                if (doc?.Maps == null)
                    throw new InvalidDataException("Invalid maps.json format (missing 'maps' array).");

                foreach (var m in doc.Maps)
                {
                    m.Source = MapSource.Catalog;
                    MapTags.EnsureAutoTags(m);
                }

                File.WriteAllText(ModConfig.CachePath, json);
                lock (_lock) _catalogMaps = doc.Maps;

                LastStatus = $"Synced! Web: {doc.Maps.Count}, Local: {_localMaps.Count}";
                MelonLogger.Msg($"[DoeMapShare] Fetched {doc.Maps.Count} maps from {url}");
            }
            catch (Exception ex)
            {
                LastStatus = $"Fetch failed (using cache): {ex.Message}";
                MelonLogger.Warning($"[DoeMapShare] Catalog fetch error: {ex.Message}");
            }
            finally
            {
                IsFetching = false;
                enqueueMainThread(() => OnCatalogUpdated?.Invoke());
            }
        });
    }

    public bool AddOrUpdateLocalMap(MapEntry entry)
    {
        entry.Source = MapSource.Local;
        bool added;
        lock (_lock)
        {
            int idx = _localMaps.FindIndex(m => m.UniqueKey == entry.UniqueKey);
            if (idx >= 0)
            {
                _localMaps[idx] = entry;
                added = false;
            }
            else
            {
                _localMaps.Insert(0, entry);
                added = true;
            }

            var doc = new MapCatalogDocument
            {
                SchemaVersion = 1,
                UpdatedAt = DateTime.UtcNow.ToString("yyyy-MM-dd"),
                Maps = _localMaps
            };
            File.WriteAllText(ModConfig.LocalMapsPath, JsonSerializer.Serialize(doc, JsonOpts));
        }

        OnCatalogUpdated?.Invoke();
        return added;
    }

    public List<MapEntry> GetFiltered(
        List<MapEntry> mySaved,
        string sourceFilter,
        string realmFilter,
        string modeFilter,
        ICollection<string>? requiredTags = null)
    {
        var combined = new List<MapEntry>();
        var seen = new HashSet<string>();

        lock (_lock)
        {
            if (sourceFilter is "ALL" or "WEB")
            {
                foreach (var m in _catalogMaps)
                    if (seen.Add("WEB:" + m.UniqueKey)) combined.Add(m);
            }

            if (sourceFilter is "ALL" or "LOC")
            {
                foreach (var m in _localMaps)
                    if (seen.Add("LOC:" + m.UniqueKey)) combined.Add(m);
            }
        }

        if (sourceFilter is "ALL" or "MY")
        {
            foreach (var m in mySaved)
                if (seen.Add("MY:" + m.UniqueKey)) combined.Add(m);
        }

        bool hasTags = requiredTags != null && requiredTags.Count > 0;
        return combined.Where(m =>
            (realmFilter == "ALL" || m.Realm.Equals(realmFilter, StringComparison.OrdinalIgnoreCase)) &&
            (modeFilter == "ALL" || m.GameMode.Equals(modeFilter, StringComparison.OrdinalIgnoreCase)) &&
            (!hasTags || (m.Tags != null && requiredTags!.All(req => m.Tags.Any(t => t.Equals(req, StringComparison.OrdinalIgnoreCase)))))
        ).ToList();
    }
}
