# DoeMapShare — Dungeons of Eternity Map Catalog & VR Mod

A **Steam / PCVR (MelonLoader)** mod and community catalog for sharing, browsing, and launching saved dungeons in **Dungeons of Eternity** — complete with **live 2D dungeon blueprints** both in VR and on the web.

- **Web Catalog (2D Blueprints):** https://mkdimon.github.io/doe-maps/
- **Download Latest Mod (`DoeMapShare.dll`):** https://github.com/MKDimon/doe-maps/releases/latest/download/DoeMapShare.dll
- **Submit a Map:** https://github.com/MKDimon/doe-maps/issues/new?template=submit-map.yml
- **Mod Source Code:** [`mod/`](mod/)

---

## Features
- **In-Hub VR Catalog Panel** mounted right next to the *Saved Dungeons* console (toggleable via the `MAP CATALOG` button above the console).
- **Live 2D Blueprints in VR & Web:** renders real room polygons (`MapShellSlab`), doors, start/exit rooms, boss rooms, secrets, and key spawns directly from the game.
- **Multi-Tag `AND` Filtering:** filter by Source (`ALL`/`WEB`/`LOC`/`MY`), Realm, Game Mode, and combine multiple tags (`#fast`, `#boss`, `#t3-chests`, `#chests`, `#secret`, `#keys`, `#high-xp`, `#large`, `#farm`, `#speedrun`, `#solo`, `#coop`).
- **One-Click Launch & Save:** load any community map directly onto the Hub Dungeon Scanner (`LAUNCH`) or add it to your profile's Saved Dungeons (`SAVE`).
- **Co-op Friendly:** only the **lobby host** needs the mod installed — other players in your lobby receive the dungeon seed via standard game sync.
- **Easy Sharing (`DOE1-...` codes & `UPLOAD`):** copy compact share codes or click `UPLOAD` to open a pre-filled GitHub submission form (including 2D layout, chest/T3/key info, tags, and description).

---

## Installation (Steam / PCVR)
1. Install **[MelonLoader](https://melonwiki.xyz/)** (`v0.6+` / `v0.7+`, IL2CPP) onto your **Dungeons of Eternity** installation folder.
2. Launch the game once so MelonLoader generates the `Mods/` and `UserData/` folders, then close the game.
3. Download **[`DoeMapShare.dll`](https://github.com/MKDimon/doe-maps/releases/latest/download/DoeMapShare.dll)** and place it into:
   ```text
   <Steam>\steamapps\common\Dungeons of Eternity\Mods\DoeMapShare.dll
   ```
4. Start the game and enter the Hub — the **MAP SHARE CATALOG** VR panel will appear next to the *Saved Dungeons* console, automatically synced with this repository's `maps.json`.

---

## Controls & Hotkeys
### In VR (Hub Panel)
- **Top bar:** `SRC` (`ALL`/`WEB`/`LOC`/`MY`) • `RLM` (Realm) • `MOD` (Game Mode) • `#TAG` + `+ADD`/`-REM`/`CLR` (multi-tag `AND` filter).
- **Bottom bar:**
  - `LAUNCH` — loads the selected map onto the Dungeon Scanner table (host only in co-op).
  - `SAVE` — adds the selected map to your profile's Saved Dungeons.
  - `COPY` — copies `DOE1-...` code to clipboard and writes `UserData\DoeMapShare\LastSharedMap.json` (with 2D blueprint).
  - `UPLOAD` — opens a pre-filled GitHub Issue form to submit the map to the shared catalog.
  - `PASTE` — imports a `DOE1-...` code from your clipboard into local maps.

### Desktop Hotkeys
- `F8` — refresh catalog from GitHub & `LocalMaps.json`
- `F9` — import a `DOE1-...` share code from clipboard
- `F10` — export your saved dungeons + current Hub scanner dungeons (with 2D layouts) to `UserData\DoeMapShare\ExportedMaps.json`
- `F11` — batch-rebuild 2D layouts for all maps in the catalog after a game update (`UserData\DoeMapShare\RebuiltCatalog.json`)

### Configuration (`UserData\MelonPreferences.cfg` → `[DoeMapShare]`)
- `CatalogUrl` — raw `maps.json` URL (defaults to this repository).
- `Language` — `"en"` (default) or `"ru"` for localized map titles/descriptions.
- `PanelOffsetX / Y / Z`, `PanelYawOffset` — fine-tune the VR panel position and angle relative to the console.

---

## Building from Source
Requires **.NET 6/8 SDK** and MelonLoader `Il2CppAssemblies` generated in your game folder:
```powershell
cd mod
dotnet build DoeMapShare.csproj -c Release
```
Update `<GameDir>` in [`mod/DoeMapShare.csproj`](mod/DoeMapShare.csproj) if your Steam library is in a custom location.

---

<details>
<summary><b>Инструкция на русском (RU)</b></summary>

### Установка (Steam / PCVR)
1. Установите **[MelonLoader](https://melonwiki.xyz/)** на **Dungeons of Eternity**.
2. Один раз запустите и закройте игру, чтобы появились папки `Mods/` и `UserData/`.
3. Скачайте **[`DoeMapShare.dll`](https://github.com/MKDimon/doe-maps/releases/latest/download/DoeMapShare.dll)** и положите в папку `Mods/` игры.
4. Запустите игру — в хабе рядом с консолью **«Сохранённые подземелья»** появится VR-панель каталога с живыми 2D-схемами, фильтрами (включая мульти-фильтр по тегам «И»), запуском в 1 клик (`LAUNCH`) и публикацией карт (`UPLOAD`).

### Полезно знать
- **Кооп:** мод нужен только **хосту** лобби — друзьям ставить его не обязательно.
- **Русский язык в моде:** в `UserData\MelonPreferences.cfg` → `[DoeMapShare]` поставьте `Language = "ru"`.
- **Горячие клавиши:** `F8` обновить каталог, `F9` вставить код `DOE1-...` из буфера, `F10` экспортировать карты + 2D-схемы, `F11` пересчитать схемы всего каталога после патча игры.

</details>
