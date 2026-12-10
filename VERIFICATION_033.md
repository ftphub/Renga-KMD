# Статическая проверка 0.3.3

- В исходниках найден единственный вызов ToJsonString(MapJson). Явно задан DefaultJsonTypeInfoResolver, сериализация до записи файла.
- Количество вызовов Test не изменилось, TestCount=149. Тест 147 расширен.
- Все JSON и XML разобраны, штатные три IFCMap совпадают с вложениями пользователя побайтово; CRC RST проверены.
- Все исходные файлы версии 0.3.2 сохранены. Изменены: README.md, src/BetaWindow.cs, src/Diagnostics.cs, src/FastenerCore.cs, src/FullLab.cs, src/LabWindow.cs, src/RengaKMD.Lab.csproj, src/ToolsWindow.cs.
- Компиляция и выполнение C# / COM API не проверялись (нет .NET SDK и Renga в этой среде).
