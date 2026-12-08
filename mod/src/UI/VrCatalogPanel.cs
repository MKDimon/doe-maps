using DoeMapShare.Models;
using DoeMapShare.Services;
using Il2Cpp;
using MelonLoader;
using Il2CppTMPro;
using UnityEngine;
using UnityEngine.Events;

namespace DoeMapShare.UI;

/// <summary>
/// World-space VR panel attached next to SavedDungeonConsole in the Hub.
/// Clones native InteractableButton and TextMeshPro prefabs from SavedDungeonConsole
/// so VR laser pointers, layers, fonts, shaders, and click sounds work natively.
/// </summary>
public sealed class VrCatalogPanel
{
    private const int RowsPerPage = 5;

    private static readonly string[] SourceFilters = { "ALL", "WEB", "LOC", "MY" };
    private static readonly string[] RealmFilters = { "ALL", "Underworld", "Sandstorm", "Vilehalls", "LavaForge", "FrostBound", "Stormgrave", "Crypts" };
    private static readonly string[] ModeFilters = { "ALL", "DungeonRaid", "CrystalHunt", "SoulHarvest", "Challenge", "TombExtraction" };

    private readonly SavedDungeonConsole _console;
    private readonly CatalogService _catalog;
    private readonly Action<Action> _enqueueMainThread;

    private GameObject? _panelRoot;
    private GameObject? _toggleRoot;
    private TextMeshPro? _headerText;
    private TextMeshPro? _statusText;
    private TextMeshPro? _pageText;
    private TextMeshPro? _detailsText;

    private TextMeshPro? _lblSrcFilter;
    private TextMeshPro? _lblRealmFilter;
    private TextMeshPro? _lblModeFilter;
    private TextMeshPro? _lblTagFilter;
    private TextMeshPro? _lblTagToggle;
    private readonly List<InteractableButton> _rowButtons = new();
    private readonly List<TextMeshPro> _rowLabels = new();
    private Texture2D? _blueprintTex;
    private Material? _blueprintMat;

    private int _srcIdx;
    private int _realmIdx;
    private int _modeIdx;
    private int _tagIdx = 1; // points to a tag in MapTags.FilterTags[1..]
    private readonly HashSet<string> _activeTags = new(StringComparer.OrdinalIgnoreCase);
    private int _page;
    private int _selectedIndex;
    private string _actionMessage = "";
    private string _pendingLayoutKey = "";
    private List<MapEntry> _filtered = new();

    public bool IsAlive => _panelRoot != null;

    public VrCatalogPanel(SavedDungeonConsole console, CatalogService catalog, Action<Action> enqueueMainThread)
    {
        _console = console;
        _catalog = catalog;
        _enqueueMainThread = enqueueMainThread;
    }

    public bool Build()
    {
        try
        {
            var templateBtn = FindTemplateButton(_console);
            var templateTmp = FindTemplateText(_console);

            if (templateBtn == null || templateTmp == null)
            {
                MelonLogger.Warning($"[DoeMapShare] Could not find UI templates on SavedDungeonConsole (btn={templateBtn != null}, tmp={templateTmp != null}).");
                return false;
            }

            // Determine screen anchor (controlParent is the console desk at y ~ 1.18m)
            Transform anchor = _console.controlParent != null ? _console.controlParent.transform : _console.transform;
            Vector3 anchorPos = anchor.position;
            float consoleYaw = templateTmp.transform.rotation.eulerAngles.y;

            // Stand the panel cleanly upright (gentle 6-degree tilt, aligned neatly with console)
            Quaternion uprightRot = Quaternion.Euler(6f, consoleYaw, 0f);
            Vector3 rightDir = Quaternion.Euler(0f, consoleYaw, 0f) * Vector3.right;
            Vector3 backToPlayer = -(Quaternion.Euler(0f, consoleYaw, 0f) * Vector3.forward);

            MelonLogger.Msg($"[DoeMapShare] Anchor='{anchor.name}' pos={anchorPos} yaw={consoleYaw:F1} " +
                            $"btn='{templateBtn.name}' tmp='{templateTmp.name}' tmpFontSize={templateTmp.fontSize:F2} tmpActive={templateTmp.gameObject.activeInHierarchy}");

            // 1. Toggle button floating cleanly above the native console
            _toggleRoot = new GameObject("DoeMapShare_Toggle");
            _toggleRoot.transform.position = anchorPos + Vector3.up * 0.44f + backToPlayer * 0.04f;
            _toggleRoot.transform.rotation = uprightRot;
            _toggleRoot.transform.localScale = Vector3.one * 0.85f;

            CreateButton(
                templateBtn,
                templateTmp,
                _toggleRoot.transform,
                "Btn_ToggleCatalog",
                "MAP CATALOG",
                Vector3.zero,
                new Vector2(0.32f, 0.070f),
                TogglePanelVisibility,
                out _);

            // 2. Main VR Panel positioned neatly to the right of SavedDungeonConsole at chest/eye height
            _panelRoot = new GameObject("DoeMapShare_VrPanel");
            _panelRoot.transform.position = anchorPos
                + rightDir * ModConfig.PanelOffsetX.Value
                + Vector3.up * (0.34f + ModConfig.PanelOffsetY.Value)
                + backToPlayer * ModConfig.PanelOffsetZ.Value;
            _panelRoot.transform.rotation = uprightRot * Quaternion.Euler(0f, ModConfig.PanelYawOffset.Value, 0f);
            _panelRoot.transform.localScale = Vector3.one * 0.82f;

            BuildBackdrop(_panelRoot.transform, templateBtn);

            // Header & Status
            _headerText = CreateLabel(templateTmp, _panelRoot.transform, "Lbl_Header",
                "<b>MAP SHARE CATALOG</b>",
                new Vector3(0f, 0.43f, -0.02f), 0.42f, new Vector2(1.08f, 0.07f), TextAlignmentOptions.Center);

            _statusText = CreateLabel(templateTmp, _panelRoot.transform, "Lbl_Status",
                _catalog.LastStatus,
                new Vector3(0f, 0.378f, -0.02f), 0.22f, new Vector2(1.08f, 0.05f), TextAlignmentOptions.Center);

            // Filter row: SRC | REALM | MODE | TAG (cycle) | +/- (AND toggle/clear)
            var filterSize = new Vector2(0.215f, 0.058f);
            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_FilterSrc", "SRC: ALL",
                new Vector3(-0.422f, 0.312f, -0.02f), filterSize, () =>
                {
                    _srcIdx = (_srcIdx + 1) % SourceFilters.Length;
                    _page = 0;
                    _selectedIndex = 0;
                    RefreshUI();
                }, out _lblSrcFilter);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_FilterRealm", "REALM: ALL",
                new Vector3(-0.197f, 0.312f, -0.02f), filterSize, () =>
                {
                    _realmIdx = (_realmIdx + 1) % RealmFilters.Length;
                    _page = 0;
                    _selectedIndex = 0;
                    RefreshUI();
                }, out _lblRealmFilter);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_FilterMode", "MODE: ALL",
                new Vector3(0.028f, 0.312f, -0.02f), filterSize, () =>
                {
                    _modeIdx = (_modeIdx + 1) % ModeFilters.Length;
                    _page = 0;
                    _selectedIndex = 0;
                    RefreshUI();
                }, out _lblModeFilter);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_FilterTag", "#FAST",
                new Vector3(0.253f, 0.312f, -0.02f), filterSize, () =>
                {
                    _tagIdx = (_tagIdx + 1) % MapTags.FilterTags.Length;
                    RefreshUI();
                }, out _lblTagFilter);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_TagToggle", "+TAG",
                new Vector3(0.450f, 0.312f, -0.02f), new Vector2(0.155f, 0.058f), () =>
                {
                    string cur = MapTags.FilterTags[_tagIdx];
                    if (cur == "ALL")
                        _activeTags.Clear();
                    else if (!_activeTags.Remove(cur))
                        _activeTags.Add(cur);
                    _page = 0;
                    _selectedIndex = 0;
                    RefreshUI();
                }, out _lblTagToggle);

            // Left column: 5 Map rows (x = -0.18, width = 0.70)
            _rowButtons.Clear();
            _rowLabels.Clear();
            var rowSize = new Vector2(0.70f, 0.064f);
            for (int i = 0; i < RowsPerPage; i++)
            {
                int rowSlot = i;
                float y = 0.222f - i * 0.074f;
                var rowBtn = CreateButton(templateBtn, templateTmp, _panelRoot.transform, $"Btn_Row_{i}", "-",
                    new Vector3(-0.18f, y, -0.02f), rowSize, () => SelectRow(rowSlot), out var rowLbl);
                _rowButtons.Add(rowBtn);
                _rowLabels.Add(rowLbl);
            }

            // Right column: Live 2D Blueprint Schematic Quad (0.34m x 0.34m)
            BuildBlueprintQuad(_panelRoot.transform, new Vector3(0.365f, 0.074f, -0.02f), 0.355f);

            // Pagination + Refresh row
            var navSize = new Vector2(0.24f, 0.056f);
            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Prev", "< PREV",
                new Vector3(-0.405f, -0.165f, -0.02f), navSize, () =>
                {
                    if (_page > 0) _page--;
                    RefreshUI();
                }, out _);

            _pageText = CreateLabel(templateTmp, _panelRoot.transform, "Lbl_Page", "1 / 1",
                new Vector3(-0.135f, -0.165f, -0.02f), 0.26f, new Vector2(0.26f, 0.06f), TextAlignmentOptions.Center);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Next", "NEXT >",
                new Vector3(0.135f, -0.165f, -0.02f), navSize, () =>
                {
                    int maxPage = Math.Max(0, (_filtered.Count - 1) / RowsPerPage);
                    if (_page < maxPage) _page++;
                    RefreshUI();
                }, out _);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Refresh", "REFRESH",
                new Vector3(0.405f, -0.165f, -0.02f), navSize, () =>
                {
                    _actionMessage = "Refreshing catalog...";
                    RefreshUI();
                    _catalog.RefreshAsync(_enqueueMainThread);
                }, out _);

            // Details box (4 crisp lines: Title/Stats, Chests/Keys/Tags, Description)
            _detailsText = CreateLabel(templateTmp, _panelRoot.transform, "Lbl_Details",
                "Select a map to view details.",
                new Vector3(0f, -0.288f, -0.02f), 0.20f, new Vector2(1.06f, 0.155f), TextAlignmentOptions.TopLeft);
            _detailsText.enableWordWrapping = true;
            _detailsText.overflowMode = TextOverflowModes.Ellipsis;

            // Bottom action buttons (5 compact buttons: LAUNCH | SAVE | COPY | UPLOAD | PASTE)
            var actSize = new Vector2(0.198f, 0.068f);
            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Launch", "LAUNCH",
                new Vector3(-0.424f, -0.415f, -0.02f), actSize, OnLaunchClicked, out _);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Save", "SAVE",
                new Vector3(-0.212f, -0.415f, -0.02f), actSize, OnSaveClicked, out _);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_CopyCode", "COPY",
                new Vector3(0.0f, -0.415f, -0.02f), actSize, OnCopyCodeClicked, out _);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_Upload", "UPLOAD",
                new Vector3(0.212f, -0.415f, -0.02f), actSize, OnUploadClicked, out _);

            CreateButton(templateBtn, templateTmp, _panelRoot.transform, "Btn_PasteCode", "PASTE",
                new Vector3(0.424f, -0.415f, -0.02f), actSize, OnPasteCodeClicked, out _);

            _panelRoot.SetActive(ModConfig.PanelVisibleByDefault.Value);

            _catalog.OnCatalogUpdated += HandleCatalogUpdated;
            RefreshUI();

            MelonLogger.Msg("[DoeMapShare] VR Catalog Panel attached next to SavedDungeonConsole.");
            return true;
        }
        catch (Exception ex)
        {
            MelonLogger.Error($"[DoeMapShare] Failed to build VR panel: {ex}");
            Destroy();
            return false;
        }
    }

    public void Destroy()
    {
        _catalog.OnCatalogUpdated -= HandleCatalogUpdated;
        if (_panelRoot != null) UnityEngine.Object.Destroy(_panelRoot);
        if (_toggleRoot != null) UnityEngine.Object.Destroy(_toggleRoot);
        if (_blueprintTex != null) UnityEngine.Object.Destroy(_blueprintTex);
        if (_blueprintMat != null) UnityEngine.Object.Destroy(_blueprintMat);
        _panelRoot = null;
        _toggleRoot = null;
        _blueprintTex = null;
        _blueprintMat = null;
    }

    public void TogglePanelVisibility()
    {
        if (_panelRoot == null) return;
        _panelRoot.SetActive(!_panelRoot.activeSelf);
        if (_panelRoot.activeSelf) RefreshUI();
    }

    private void HandleCatalogUpdated()
    {
        if (!IsAlive) return;
        RefreshUI();
    }

    private void SelectRow(int rowSlot)
    {
        int idx = _page * RowsPerPage + rowSlot;
        if (idx < 0 || idx >= _filtered.Count) return;
        _selectedIndex = idx;
        _actionMessage = "";
        RefreshUI();
    }

    private MapEntry? GetSelectedMap()
    {
        if (_selectedIndex < 0 || _selectedIndex >= _filtered.Count) return null;
        return _filtered[_selectedIndex];
    }

    private void OnLaunchClicked()
    {
        var map = GetSelectedMap();
        if (map == null)
        {
            _actionMessage = "No map selected.";
            RefreshUI();
            return;
        }

        DungeonGameBridge.LaunchMap(map, _console, out _actionMessage);
        RefreshUI();
    }

    private void OnSaveClicked()
    {
        var map = GetSelectedMap();
        if (map == null)
        {
            _actionMessage = "No map selected.";
            RefreshUI();
            return;
        }

        DungeonGameBridge.SaveMapToMyDungeons(map, _console, out _actionMessage);
        RefreshUI();
    }

    private void OnCopyCodeClicked()
    {
        var map = GetSelectedMap();
        if (map == null)
        {
            _actionMessage = "No map selected.";
            RefreshUI();
            return;
        }

        string code = DungeonGameBridge.CopyShareCode(map);
        string preview = code.Length > 24 ? code[..24] + "..." : code;
        _actionMessage = $"Copied! {preview} (also saved to LastSharedCode.txt)";
        RefreshUI();
    }

    private void OnUploadClicked()
    {
        var map = GetSelectedMap();
        if (map == null)
        {
            _actionMessage = "No map selected.";
            RefreshUI();
            return;
        }

        DungeonGameBridge.OpenUploadInBrowser(map, out _actionMessage);
        RefreshUI();
    }

    private void OnPasteCodeClicked()
    {
        string clip = DungeonGameBridge.GetClipboardText();
        if (!MapCodeCodec.TryDecode(clip, out var map, out string err) || map == null)
        {
            _actionMessage = $"Paste failed: {err}";
            RefreshUI();
            return;
        }

        bool added = _catalog.AddOrUpdateLocalMap(map);
        _srcIdx = 0; // ALL
        _realmIdx = 0;
        _modeIdx = 0;
        _actionMessage = added ? $"Imported '{map.Title}'!" : $"Updated '{map.Title}'!";
        RefreshUI();

        int idx = _filtered.FindIndex(m => m.UniqueKey == map.UniqueKey);
        if (idx >= 0)
        {
            _selectedIndex = idx;
            _page = idx / RowsPerPage;
            RefreshUI();
        }
    }

    public void RefreshUI()
    {
        if (!IsAlive) return;

        string src = SourceFilters[_srcIdx];
        string realm = RealmFilters[_realmIdx];
        string mode = ModeFilters[_modeIdx];
        string curTag = MapTags.FilterTags[_tagIdx];

        var mySaved = DungeonGameBridge.GetMySavedDungeons();
        _filtered = _catalog.GetFiltered(mySaved, src, realm, mode, _activeTags);

        int totalPages = Math.Max(1, (_filtered.Count + RowsPerPage - 1) / RowsPerPage);
        _page = Math.Clamp(_page, 0, totalPages - 1);
        if (_filtered.Count == 0) _selectedIndex = -1;
        else _selectedIndex = Math.Clamp(_selectedIndex, 0, _filtered.Count - 1);

        if (_lblSrcFilter != null) _lblSrcFilter.text = $"SRC: {src}";
        if (_lblRealmFilter != null) _lblRealmFilter.text = $"RLM: {(realm == "ALL" ? "ALL" : MapEntry.ShortRealm(realm))}";
        if (_lblModeFilter != null) _lblModeFilter.text = $"MOD: {(mode == "ALL" ? "ALL" : MapEntry.ShortMode(mode))}";
        if (_lblTagFilter != null) _lblTagFilter.text = curTag == "ALL" ? "TAG: CLR" : $"#{curTag.ToUpperInvariant()}";
        if (_lblTagToggle != null)
        {
            _lblTagToggle.text = curTag == "ALL"
                ? $"CLR ({_activeTags.Count})"
                : (_activeTags.Contains(curTag) ? "-REM" : "+ADD");
        }

        if (_statusText != null)
        {
            string tagBanner = _activeTags.Count > 0
                ? $"AND: {string.Join(" ", _activeTags.Select(t => $"#{t}"))}  |  "
                : "";
            _statusText.text = tagBanner + (string.IsNullOrEmpty(_actionMessage) ? _catalog.LastStatus : _actionMessage);
        }

        if (_pageText != null)
            _pageText.text = $"{_page + 1} / {totalPages} ({_filtered.Count})";

        bool useRu = string.Equals(ModConfig.Language.Value, "ru", StringComparison.OrdinalIgnoreCase);

        for (int i = 0; i < _rowButtons.Count; i++)
        {
            int idx = _page * RowsPerPage + i;
            var btn = _rowButtons[i];
            var lbl = _rowLabels[i];
            if (idx < _filtered.Count)
            {
                btn.gameObject.SetActive(true);
                string label = _filtered[idx].ShortLabel(useRu);
                if (idx == _selectedIndex) label = $"> {label} <";
                lbl.text = label;
                lbl.color = idx == _selectedIndex ? new Color(0.22f, 0.82f, 1f, 1f) : Color.white;
            }
            else
            {
                btn.gameObject.SetActive(false);
            }
        }

        var sel = GetSelectedMap();
        if (sel != null && sel.Layout == null)
        {
            // Fast sync check first, otherwise generate asynchronously via native coroutine
            sel.Layout = DungeonLayoutExporter.TryExtractFromScanner(sel.Realm, sel.GameMode, sel.Seed);
            if (sel.Layout != null)
            {
                MapTags.EnsureAutoTags(sel);
            }
            else if (_pendingLayoutKey != sel.UniqueKey)
            {
                _pendingLayoutKey = sel.UniqueKey;
                var targetMap = sel;
                MelonCoroutines.Start(DungeonLayoutExporter.GenerateLayoutCoroutine(
                    targetMap.Realm, targetMap.GameMode, targetMap.Seed, layout =>
                    {
                        if (layout != null)
                        {
                            targetMap.Layout = layout;
                            MapTags.EnsureAutoTags(targetMap);
                            if (IsAlive) RefreshUI();
                        }
                    }));
            }
        }
        if (_blueprintTex != null)
            VrBlueprintRenderer.Render(_blueprintTex, sel?.Layout);

        if (_detailsText != null)
        {
            if (sel == null)
            {
                _detailsText.text = "No maps match current filters.\nUse REFRESH or PASTE CODE (DOE1-...).";
            }
            else
            {
                string xpStr = sel.Layout?.XpBonus != null ? $" | +{sel.Layout.XpBonus} XP" : "";
                string roomsStr = sel.Layout != null ? $" | {sel.Layout.MainPathCount}/{sel.Layout.Rooms.Count} rooms" : "";

                var lootParts = new List<string>();
                if (sel.Chests.HasValue)
                    lootParts.Add(sel.ChestsT3.HasValue ? $"Chests: {sel.Chests} (T3: {sel.ChestsT3})" : $"Chests: {sel.Chests}");
                else if (sel.ChestsT3.HasValue)
                    lootParts.Add($"T3 Chests: {sel.ChestsT3}");

                int? kCount = sel.Keys ?? (sel.Layout?.KeyCount > 0 ? sel.Layout.KeyCount : null);
                if (kCount.HasValue || sel.EnoughKeys.HasValue)
                {
                    string kNum = kCount.HasValue ? kCount.Value.ToString() : "?";
                    string kOk = sel.EnoughKeys == true ? " (OK)" : sel.EnoughKeys == false ? " (SHORT)" : "";
                    lootParts.Add($"Keys: {kNum}{kOk}");
                }
                if (sel.Tags is { Count: > 0 })
                    lootParts.Add($"<color=#38bdf8>{string.Join(" ", sel.Tags.Select(t => $"#{t}"))}</color>");

                string lootLine = lootParts.Count > 0 ? string.Join(" | ", lootParts) : "";
                string desc = sel.DisplayDescription(useRu).Trim();
                if (desc.Length > 105) desc = desc[..102] + "...";

                _detailsText.text =
                    $"<b>{sel.DisplayTitle(useRu)}</b> ({sel.Author}) — {sel.Realm}/{sel.GameMode} | Seed: {sel.Seed}{roomsStr}{xpStr}\n" +
                    (string.IsNullOrEmpty(lootLine) ? "" : lootLine + "\n") +
                    desc;
            }
        }
    }

    private static InteractableButton? FindTemplateButton(SavedDungeonConsole console)
    {
        var buttons = console.GetComponentsInChildren<InteractableButton>(true);
        if (buttons == null || buttons.Length == 0) return null;

        foreach (var b in buttons)
        {
            if (b != null && b.label != null && b.background != null)
                return b;
        }
        return buttons[0];
    }

    private static TextMeshPro? FindTemplateText(SavedDungeonConsole console)
    {
        if (console.countText != null) return console.countText;
        if (console.saveSlotsRemainingText != null) return console.saveSlotsRemainingText;
        if (console.dungeonRealmText != null) return console.dungeonRealmText;
        return console.GetComponentInChildren<TextMeshPro>(true);
    }

    private static void BuildBackdrop(Transform parent, InteractableButton templateBtn)
    {
        var bg = GameObject.CreatePrimitive(PrimitiveType.Cube);
        bg.name = "Backdrop";
        bg.transform.SetParent(parent, false);
        bg.transform.localPosition = new Vector3(0f, 0f, 0.015f);
        bg.transform.localScale = new Vector3(1.16f, 0.98f, 0.02f);

        // Remove collider so backdrop can never intercept VR laser clicks meant for buttons
        var col = bg.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.Destroy(col);

        var mr = bg.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            Material? mat = null;
            if (templateBtn.background != null && templateBtn.background.sharedMaterial != null)
            {
                mat = new Material(templateBtn.background.sharedMaterial);
            }
            else
            {
                var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
                if (shader != null) mat = new Material(shader);
            }

            if (mat != null)
            {
                var dark = new Color(0.06f, 0.08f, 0.12f, 0.95f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", dark);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", dark);
                mr.sharedMaterial = mat;
            }
        }
    }

    private static TextMeshPro CreateLabel(
        TextMeshPro template,
        Transform parent,
        string name,
        string text,
        Vector3 localPos,
        float fontSize,
        Vector2 rectSize,
        TextAlignmentOptions alignment)
    {
        var go = UnityEngine.Object.Instantiate(template.gameObject, parent);
        go.name = name;
        go.layer = 0; // Default layer — always rendered by main VR camera
        go.SetActive(true);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        var mr = go.GetComponent<MeshRenderer>();
        if (mr != null) mr.enabled = true;

        var tmp = go.GetComponent<TextMeshPro>();
        tmp.enabled = true;
        if (tmp.font != null && tmp.font.material != null)
            tmp.fontSharedMaterial = tmp.font.material;

        tmp.margin = Vector4.zero;
        tmp.enableAutoSizing = false;
        tmp.fontSize = fontSize;
        tmp.alignment = alignment;
        tmp.enableWordWrapping = rectSize.y > 0.09f;
        tmp.overflowMode = TextOverflowModes.Overflow;
        tmp.color = Color.white;
        tmp.alpha = 1f;
        tmp.faceColor = new Color32(255, 255, 255, 255);
        tmp.text = text;

        var rt = go.GetComponent<RectTransform>();
        if (rt != null)
        {
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = rectSize;
            rt.localPosition = localPos;
        }

        tmp.ForceMeshUpdate(true, true);

        if (name == "Lbl_Header")
        {
            string fName = tmp.font != null ? tmp.font.name : "null";
            string sName = tmp.fontSharedMaterial != null && tmp.fontSharedMaterial.shader != null
                ? tmp.fontSharedMaterial.shader.name : "null";
            MelonLogger.Msg($"[DoeMapShare] Header TMP: font='{fName}' shader='{sName}' chars={tmp.textInfo?.characterCount} bounds={tmp.textBounds} layer={go.layer} mrEnabled={mr?.enabled}");
        }

        return tmp;
    }

    private void BuildBlueprintQuad(Transform parent, Vector3 localPos, float sizeMeters)
    {
        _blueprintTex = VrBlueprintRenderer.CreateTexture();

        var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
        quad.name = "BlueprintPreview";
        quad.layer = 0;
        quad.transform.SetParent(parent, false);
        quad.transform.localPosition = localPos;
        quad.transform.localRotation = Quaternion.identity;
        quad.transform.localScale = new Vector3(sizeMeters, sizeMeters, 1f);

        var col = quad.GetComponent<Collider>();
        if (col != null) UnityEngine.Object.Destroy(col);

        var mr = quad.GetComponent<MeshRenderer>();
        if (mr != null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Texture") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                _blueprintMat = new Material(shader);
                if (_blueprintMat.HasProperty("_BaseMap")) _blueprintMat.SetTexture("_BaseMap", _blueprintTex);
                if (_blueprintMat.HasProperty("_MainTex")) _blueprintMat.SetTexture("_MainTex", _blueprintTex);
                if (_blueprintMat.HasProperty("_BaseColor")) _blueprintMat.SetColor("_BaseColor", Color.white);
                if (_blueprintMat.HasProperty("_Color")) _blueprintMat.SetColor("_Color", Color.white);
                mr.sharedMaterial = _blueprintMat;
            }
        }
    }

    private static InteractableButton CreateButton(
        InteractableButton template,
        TextMeshPro templateTmp,
        Transform parent,
        string name,
        string label,
        Vector3 localPos,
        Vector2 sizeMeters,
        Action onClick,
        out TextMeshPro createdLabel)
    {
        var go = UnityEngine.Object.Instantiate(template.gameObject, parent);
        go.name = name;
        go.SetActive(false);

        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one;

        // Hide any cloned icon/mesh children (like the red trash-can icon on the Delete button)
        foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            mr.enabled = false;
        foreach (var tmpChild in go.GetComponentsInChildren<TextMeshPro>(true))
            tmpChild.gameObject.SetActive(false);

        // Build a clean sleek dark-blue plate in exact metric dimensions
        var plate = GameObject.CreatePrimitive(PrimitiveType.Cube);
        plate.name = "Plate";
        plate.transform.SetParent(go.transform, false);
        plate.transform.localPosition = Vector3.zero;
        plate.transform.localScale = new Vector3(sizeMeters.x, sizeMeters.y, 0.012f);
        var plateCol = plate.GetComponent<Collider>();
        if (plateCol != null) UnityEngine.Object.Destroy(plateCol);

        var plateMr = plate.GetComponent<MeshRenderer>();
        if (plateMr != null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Unlit") ?? Shader.Find("Unlit/Color") ?? Shader.Find("Sprites/Default");
            if (shader != null)
            {
                var mat = new Material(shader);
                var col = new Color(0.11f, 0.16f, 0.25f, 1f);
                if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
                if (mat.HasProperty("_Color")) mat.SetColor("_Color", col);
                plateMr.sharedMaterial = mat;
            }
        }

        // Attach crisp centered TextMeshPro label in front of the plate
        var lblTmp = CreateLabel(
            templateTmp,
            go.transform,
            "Label",
            label,
            new Vector3(0f, 0f, -0.012f),
            0.30f,
            new Vector2(sizeMeters.x * 0.94f, sizeMeters.y * 0.9f),
            TextAlignmentOptions.Center);
        lblTmp.enableAutoSizing = true;
        lblTmp.fontSizeMin = 0.14f;
        lblTmp.fontSizeMax = 0.34f;

        // Match BoxCollider to exact button dimensions for VR laser pointer
        var box = go.GetComponent<BoxCollider>() ?? go.AddComponent<BoxCollider>();
        box.center = Vector3.zero;
        box.size = new Vector3(sizeMeters.x, sizeMeters.y, 0.025f);

        var btn = go.GetComponent<InteractableButton>();
        btn.label = lblTmp;
        btn.background = plateMr;
        btn.collider = box;
        btn.mode = InteractableButton.Mode.PointerAndTrigger;
        btn.holdToPress = false;
        btn.rotateTowardsPlayer = false;
        btn.maxTraceRange = 10f;
        btn.defaultScale = Vector3.one;
        btn.hoverScale = new Vector3(1.04f, 1.06f, 1f);
        btn.pressedScale = new Vector3(0.96f, 0.94f, 1f);

        btn.onPressed = new UnityEvent();
        btn.onHover = new UnityEvent<bool>();
        btn.onStartHolding = new UnityEvent();
        btn.onInterrupted = new UnityEvent();

        btn.onPressed.AddListener((UnityAction)(() =>
        {
            try
            {
                onClick();
            }
            catch (Exception ex)
            {
                MelonLogger.Error($"[DoeMapShare] Button '{name}' error: {ex}");
            }
        }));

        go.SetActive(true);
        btn.InitColliders(true);
        createdLabel = lblTmp;
        return btn;
    }
}
