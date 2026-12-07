using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using DoeMapShare.Services;
using DoeMapShare.UI;
using HarmonyLib;
using Il2Cpp;
using MelonLoader;

[assembly: MelonInfo(typeof(DoeMapShare.ModMain), "DoeMapShare", "1.0.0", "Dmitry")]
[assembly: MelonGame("Othergate LLC", "Dungeons of Eternity")]

namespace DoeMapShare;

public sealed class ModMain : MelonMod
{
    public static ModMain? Instance { get; private set; }
    public CatalogService Catalog { get; } = new();

    private readonly ConcurrentQueue<Action> _mainThreadQueue = new();
    private VrCatalogPanel? _activePanel;
    private SavedDungeonConsole? _activeConsole;

    public override void OnInitializeMelon()
    {
        Instance = this;
        ModConfig.Init();
        Catalog.Initialize();

        if (ModConfig.AutoFetchOnStart.Value)
            Catalog.RefreshAsync(EnqueueMainThread);

        MelonLogger.Msg("[DoeMapShare] Initialized! Hotkeys: F8=Refresh, F9=Import Clipboard Code, F10=Export My Saved Dungeons.");
    }

    public void EnqueueMainThread(Action action)
    {
        _mainThreadQueue.Enqueue(action);
    }

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int vKey);

    private const int VkF8 = 0x77;
    private const int VkF9 = 0x78;
    private const int VkF10 = 0x79;
    private const int VkF11 = 0x7A;

    private bool _prevF8;
    private bool _prevF9;
    private bool _prevF10;
    private bool _prevF11;

    private static bool IsKeyPressedOnce(int vKey, ref bool prev)
    {
        bool down = (GetAsyncKeyState(vKey) & 0x8000) != 0;
        bool triggered = down && !prev;
        prev = down;
        return triggered;
    }

    public override void OnUpdate()
    {
        while (_mainThreadQueue.TryDequeue(out var action))
        {
            try { action(); }
            catch (Exception ex) { MelonLogger.Error($"[DoeMapShare] MainThread action error: {ex}"); }
        }

        if (!ModConfig.EnableDesktopHotkeys.Value) return;

        if (IsKeyPressedOnce(VkF8, ref _prevF8))
        {
            MelonLogger.Msg("[DoeMapShare] [F8] Refreshing catalog...");
            Catalog.RefreshAsync(EnqueueMainThread);
        }
        else if (IsKeyPressedOnce(VkF9, ref _prevF9))
        {
            string clip = DungeonGameBridge.GetClipboardText();
            if (MapCodeCodec.TryDecode(clip, out var map, out string err) && map != null)
            {
                Catalog.AddOrUpdateLocalMap(map);
                MelonLogger.Msg($"[DoeMapShare] [F9] Imported '{map.Title}' ({map.Realm}/{map.GameMode}, seed={map.Seed}) into LocalMaps.json!");
            }
            else
            {
                MelonLogger.Warning($"[DoeMapShare] [F9] Clipboard import failed: {err}");
            }
        }
        else if (IsKeyPressedOnce(VkF10, ref _prevF10))
        {
            int count = DungeonGameBridge.ExportAllMySavedDungeons();
            MelonLogger.Msg($"[DoeMapShare] [F10] Exported {count} dungeons (saved + hub) to {ModConfig.ExportedMapsPath}");
        }
        else if (IsKeyPressedOnce(VkF11, ref _prevF11))
        {
            var (total, updated) = DungeonGameBridge.RebuildCatalogLayouts();
            MelonLogger.Msg($"[DoeMapShare] [F11] Batch rebuilt {updated}/{total} catalog layouts -> {ModConfig.RebuiltCatalogPath}");
        }
    }

    internal void OnSavedDungeonConsoleStarted(SavedDungeonConsole console)
    {
        if (console == null) return;
        if (_activeConsole == console && _activePanel is { IsAlive: true }) return;

        _activePanel?.Destroy();
        _activeConsole = console;
        _activePanel = new VrCatalogPanel(console, Catalog, EnqueueMainThread);
        _activePanel.Build();
    }

    internal void OnSavedDungeonConsoleDestroyed(SavedDungeonConsole console)
    {
        if (_activeConsole == console)
        {
            _activePanel?.Destroy();
            _activePanel = null;
            _activeConsole = null;
        }
    }
}

[HarmonyPatch(typeof(SavedDungeonConsole), nameof(SavedDungeonConsole.Start))]
internal static class Patch_SavedDungeonConsole_Start
{
    private static void Postfix(SavedDungeonConsole __instance)
    {
        ModMain.Instance?.OnSavedDungeonConsoleStarted(__instance);
    }
}

[HarmonyPatch(typeof(SavedDungeonConsole), nameof(SavedDungeonConsole.OnDestroy))]
internal static class Patch_SavedDungeonConsole_OnDestroy
{
    private static void Prefix(SavedDungeonConsole __instance)
    {
        ModMain.Instance?.OnSavedDungeonConsoleDestroyed(__instance);
    }
}
