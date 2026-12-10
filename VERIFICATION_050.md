# Статическая проверка 0.5.0 RC

- Исходная база: точный архив 0.4.1. Отчёт 0.4.0 проверен: PASS=115; OBSERVE=37; FAIL=0; SKIP=17 (169 сценариев). Изменения 0.4.1 ещё не подтверждены пользователем.
- Побайтово сохранены 50 защищённых файлов SDK, RST/Lua/JSON, IFCMap, STEP, RNP/IFC, RstBuilder и ресурсов, а также 10 основных исходников: NativeCore, BaseNodeCore, ConnectionCore, BetaCore, FastenerMeshCheck, IfcPlateBores, NumberingCore, ShippingCore, LibraryStore, BoltPatternCore.
- Проверено чтение 16 JSON, 2 XML и целостность RST-контейнеров.
- Лексическая проверка разделителей 26 C# файлов, арность 7 вызовов StagedObject (11 аргументов), порядок прежних тестов и количество: 170 + 15 = 185.
- Уникальность 16 ключей страниц. Независимая арифметическая проверка номинальных габаритов новой контрольной пары балка–колонна, контакта двух пластин и зазора болтов до каркаса. Это не выполнение C# или Renga.
- Запуск WPF, компиляция C#, COM interop, геометрические тесты и новый экспорт IFC не выполнялись. Нет Windows/Visual Studio и установленной Renga. Статические проверки не гарантируют успешную сборку.

Изменённые файлы:
- `README.md`
- `src/BetaWindow.cs`
- `src/CustomNodeCore.cs`
- `src/FastenerCore.cs`
- `src/FullLab.cs`
- `src/LabWindow.cs`
- `src/ModelNodeWindow.cs`
- `src/ModelNodesCore.cs`
- `src/RengaKMD.Lab.csproj`

Новые файлы:
- `OPEN_ISSUES_050.md`
- `QUICKSTART_050.md`
- `TESTS_050.md`
- `src/StarterRecipes.cs`
- `src/WorkbenchCore.cs`
- `src/WorkbenchTests.cs`
- `src/WorkbenchTools.cs`
- `src/WorkbenchWindow.cs`
