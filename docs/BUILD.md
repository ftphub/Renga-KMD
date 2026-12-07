# Сборка и структура проекта

## Требования

- Visual Studio 2022, рабочая нагрузка «Разработка классических приложений .NET», MSBuild и .NET 8 SDK.
- Windows x64, SDK Renga COM API 2.51: `RengaCOMAPI.tlb` и `Renga.NET8.PluginUtility.dll`.
- Три штатных IFC JSON из совместимой установки Renga: `export_type.json`, `export_attr_qto_pset.json`, `export_layer.json`.
- Опционально STDL SDK 4.4 (`RstBuilder.exe`, `StyleTemplate.dll`) для пересборки RST.

## Сборка

В Developer PowerShell for VS 2022 из корня репозитория:

```powershell
.\PREPARE_SDK.ps1 -SdkZip 'D:\SDK\RengaSDK.zip'
.\PREPARE_IFCMAP.ps1 -Directory 'D:\Renga\IFCMap'
.\BUILD.ps1
```

Можно открыть `RengaKMD.Lab.sln` и выбрать **Release | x64** после подготовки зависимостей. Выход: `_build/RengaKMD.Lab`. COMFileReference требует Windows/MSBuild; обычный `dotnet build` на Linux не является поддерживаемым способом. Если нужен новый RST, положите инструменты официального SDK в `tools/RstBuilder/`; `BUILD_RST.ps1` автоматически воспользуется ими. Без них используются семь приложенных RST из `src/Fasteners`.

Сценарии подготовки и упаковки обновлены для публикации: проверка семи шаблонов вместо шести, необязательный локальный RstBuilder, локальные IFC-настройки. C# и проектный файл сохранены без изменений от испытанной версии. Изменённые PowerShell-скрипты ещё не испытаны в Windows. При сборке в VS используйте чистое дерево и проверьте комплектность выхода.

## Структура

| Путь | Назначение |
|---|---|
| `src/` | C# / WPF / COM, моделирование, интерфейс, тесты |
| `src/Fasteners/` | Lua, JSON и семь готовых RST |
| `src/Fixtures/` | Восемь STEP-примеров |
| `src/Assets/` | Иконки |
| `STDL_SOURCE/` | Раздельные исходники шаблонов |
| `sdk/` | Локальный официальный SDK (не коммитить) |
| `src/IFCMap/` | Локальные настройки IFC (не коммитить) |
| `Reference/` | Пример JSON; эталонные модели — отдельно |
| `docs/` | Руководства, снимки, результаты испытаний |

Дескриптор `RengaKMD.Lab.rndesc`: `<Version>1.0</Version>` — версия формата описания плагина, не номер релиза. Номер сборки 1.0.3 задаётся в `RengaKMD.Lab.csproj`.
