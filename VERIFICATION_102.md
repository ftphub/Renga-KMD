# Статическая проверка 1.0.2

- Сравнение с исходным архивом 1.0.1: изменено 15 файлов, добавлено 2, удалено 0 до добавления этого отчёта.
- Проверено побайтовое сохранение 46 файлов SDK, STDL, IFCMap, Reference и tools.
- XML проекта и JSON разобраны стандартными парсерами.
- Найдено 194 вызова Test с текстовым названием, число согласовано с TestCount.
- Новые методы UI-аудита присутствуют вместе с местами вызова.
- Windows-компилятор и Renga недоступны. Проверка не является компиляцией, исполнением тестов или подтверждением полного покрытия.

Изменения:
- `README.md`
- `src/BetaWindow.cs`
- `src/CustomNodeCore.cs`
- `src/FullLab.cs`
- `src/LabWindow.cs`
- `src/ModelNodeWindow.cs`
- `src/ModelNodesCore.cs`
- `src/NativeCore.cs`
- `src/ReleaseTests.cs`
- `src/RengaKMD.Lab.csproj`
- `src/ToolsWindow.cs`
- `src/UiAudit.cs`
- `src/UiAuditTests.cs`
- `src/UiCommands.cs`
- `src/WorkbenchWindow.cs`
- `FULL_ACCEPTANCE_102.md`
- `src/ExhaustiveUiTests.cs`
