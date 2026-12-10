# Статическая проверка 1.0.0 RC

- Базовый архив: RengaKMD_v0.6.0_UI_ACCEPTANCE_RC_SOURCE.zip.
- Проверены XML csproj/rndesc, JSON штатного маппинга, лексический баланс скобок C# и количество определений Test: 193. Это не компиляция.
- Побайтово сохранены SDK, исходные STDL, готовые RST, Reference и IFCMap. Основные геометрические файлы FastenerCore, FastenerMeshCheck, IfcPlateBores, NativeCore, NumberingCore, ShippingCore, ConnectionCore, BetaCore сохранены (допустима замена номера версии).
- Удалённых файлов нет.
- Компиляция Windows, выполнение COM и визуальная оценка новой версии не выполнялись.

Изменённые файлы:

- README.md
- src/AutoPlateCore.cs
- src/BetaWindow.cs
- src/BoltPatternCore.cs
- src/FullLab.cs
- src/LabWindow.cs
- src/ModelNodeWindow.cs
- src/ModelNodesCore.cs
- src/RengaKMD.Lab.csproj
- src/ToolsWindow.cs
- src/UiAudit.cs
- src/UiAuditTests.cs
- src/UiCommands.cs
- src/WorkbenchCore.cs
- src/WorkbenchTools.cs
- src/WorkbenchWindow.cs

Добавленные файлы:

- OPEN_ISSUES_100.md
- QUICKSTART_100.md
- src/ReleaseCore.cs
- src/ReleasePreview.cs
- src/ReleaseTests.cs
- src/TriangularRibCore.cs
- VERIFICATION_100.md
