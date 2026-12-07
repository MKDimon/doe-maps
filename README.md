# DoeMapShare — Community Map Catalog

Готовый шаблон репозитория для хранения и автоматического приёма карт **Dungeons of Eternity** без своего сервера.

## Как запустить свой каталог за 2 минуты
1. Создайте новый **публичный** репозиторий на GitHub (например, `doe-maps`).
2. Залейте содержимое этой папки (`maps.json` и `.github/`) в ветку `main`.
3. В файле настроек игры `UserData\MelonPreferences.cfg` найдите секцию `[DoeMapShare]` и укажите:
   ```toml
   CatalogUrl = "https://raw.githubusercontent.com/<ВАШ_НИК>/doe-maps/main/maps.json"
   ```
4. Готово! Теперь любой игрок с модом **DoeMapShare**:
   - видит все карты прямо на VR-панели в хабе и может запустить любую в один клик (`LAUNCH`) или сохранить к себе (`SAVE TO MY`);
   - может поделиться своей картой: на вкладке `MY` нажать `COPY CODE`, вставить `DOE1-...` в **GitHub Issue → Submit Saved Dungeon Map**, и GitHub Action автоматически проверит код и добавит карту в `maps.json`.
