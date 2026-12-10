# Проверка сборки исходников 0.4.0 RC

## Подтверждено в Renga пользователем (только 0.3.3)

Последний отчёт `20261204_144601_2cfae2_6603f8.zip`: 149 проверок; PASS=95, OBSERVE=37, FAIL=0, SKIP=17.

## Проверено в текущем окружении (0.4.0)

- Проверено соответствие исходников проверенному архиву 0.3.3: 9 основных файлов геометрии, маркировки и сборок (`NativeCore`, `BaseNodeCore`, `ConnectionCore`, `BetaCore`, `FastenerMeshCheck`, `IfcPlateBores`, `NumberingCore`, `ShippingCore`, `LibraryStore`) сохранены побайтово. `BoltPatternCore` расширен дополнительными методами проверки проекции и эллипса; проверенный горизонтальный сценарий сохранён. `FastenerCore` расширен экспортом и ведомостью массы.
- SDK, RST/JSON/Lua, стандартный IFC mapping, STEP fixtures, RstBuilder и эталонный RNP сохранены побайтово.
- Все JSON и XML проекта/дескриптора синтаксически разобраны.
- Проверены парность скобок и лексические токены новых C# файлов, арность вызовов StagedObject (11 аргументов), число Test-вызовов: 149 старых + 20 новых = 169.
- Контроль архива ZIP выполнен после упаковки.

**Не выполнено:** сборка C# в Visual Studio, COM interop, запуск RstBuilder и геометрические испытания 0.4.0 непосредственно в Renga. В Linux нет Windows, COM и .NET SDK; статическая проверка не заменяет компиляцию. Не утверждаем, что все новые тесты прошли.

Изменённые файлы (относительно 0.3.3):
- `README.md`
- `src/BetaWindow.cs`
- `src/BoltPatternCore.cs`
- `src/Diagnostics.cs`
- `src/FastenerCore.cs`
- `src/FullLab.cs`
- `src/LabWindow.cs`
- `src/Plugin.cs`
- `src/RengaKMD.Lab.csproj`
- `src/ToolsWindow.cs`

Добавленные файлы:
- `OPEN_ISSUES_040.md`
- `QUICKSTART_040.md`
- `Reference/Example_custom.node.json`
- `TESTS_040.md`
- `src/CustomNodeCore.cs`
- `src/ModelNodeTests.cs`
- `src/ModelNodeWindow.cs`
- `src/ModelNodesCore.cs`
