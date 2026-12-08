using MelonLoader;

namespace DoeMapShare;

public static class ModConfig
{
    public const string CategoryName = "DoeMapShare";

    public static MelonPreferences_Category Category { get; private set; } = null!;
    public static MelonPreferences_Entry<string> CatalogUrl { get; private set; } = null!;
    public static MelonPreferences_Entry<string> Language { get; private set; } = null!;
    public static MelonPreferences_Entry<bool> AutoFetchOnStart { get; private set; } = null!;
    public static MelonPreferences_Entry<bool> PanelVisibleByDefault { get; private set; } = null!;
    public static MelonPreferences_Entry<bool> EnableDesktopHotkeys { get; private set; } = null!;
    public static MelonPreferences_Entry<float> PanelOffsetX { get; private set; } = null!;
    public static MelonPreferences_Entry<float> PanelOffsetY { get; private set; } = null!;
    public static MelonPreferences_Entry<float> PanelOffsetZ { get; private set; } = null!;
    public static MelonPreferences_Entry<float> PanelYawOffset { get; private set; } = null!;

    public static string DataDir => Path.Combine(MelonLoader.Utils.MelonEnvironment.UserDataDirectory, "DoeMapShare");
    public static string LocalMapsPath => Path.Combine(DataDir, "LocalMaps.json");
    public static string CachePath => Path.Combine(DataDir, "catalog_cache.json");
    public static string ExportedMapsPath => Path.Combine(DataDir, "ExportedMaps.json");
    public static string LastSharedCodePath => Path.Combine(DataDir, "LastSharedCode.txt");
    public static string LastSharedMapJsonPath => Path.Combine(DataDir, "LastSharedMap.json");
    public static string BatchSeedsPath => Path.Combine(DataDir, "BatchSeeds.json");
    public static string RebuiltCatalogPath => Path.Combine(DataDir, "RebuiltCatalog.json");

    public static void Init()
    {
        Directory.CreateDirectory(DataDir);

        Category = MelonPreferences.CreateCategory(CategoryName, "Dungeons of Eternity — Map Share");

        CatalogUrl = Category.CreateEntry(
            "CatalogUrl",
            "https://raw.githubusercontent.com/MKDimon/doe-maps/main/maps.json",
            "GitHub Raw Catalog URL",
            "Direct raw URL to maps.json (defaults to MKDimon/doe-maps community catalog).");

        Language = Category.CreateEntry(
            "Language",
            "en",
            "Preferred map language (en / ru)");

        AutoFetchOnStart = Category.CreateEntry(
            "AutoFetchOnStart",
            true,
            "Auto-fetch catalog on startup");

        PanelVisibleByDefault = Category.CreateEntry(
            "PanelVisibleByDefault",
            true,
            "Show VR catalog panel by default in Hub");

        EnableDesktopHotkeys = Category.CreateEntry(
            "EnableDesktopHotkeys",
            true,
            "Enable desktop hotkeys (F8=Refresh, F9=Paste Code, F10=Export Saved)");

        PanelOffsetX = Category.CreateEntry("PanelOffsetX", 0.92f, "VR Panel local X offset from SavedDungeonConsole");
        PanelOffsetY = Category.CreateEntry("PanelOffsetY", 0.0f, "VR Panel local Y offset from SavedDungeonConsole");
        PanelOffsetZ = Category.CreateEntry("PanelOffsetZ", 0.08f, "VR Panel local Z offset from SavedDungeonConsole");
        PanelYawOffset = Category.CreateEntry("PanelYawOffset", 18f, "VR Panel yaw angle offset (degrees, positive turns toward console)");
    }
}
