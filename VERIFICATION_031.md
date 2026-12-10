# Статическая проверка 0.3.1 RC

- 7 вызовов StagedObject и 1 определение: по 11 аргументов/параметров; обе строки 279–280 теперь передают EntityTypes.Column.
- 149 явных вызовов Test, TestCount=149, 14 отложенных сценариев сохранены.
- Проверка парности разделителей C# по токенам Pygments: ошибок нет. Не является компиляцией.
- XML проекта и дескриптора читаются; шесть RST проходят ZIP CRC.
- Все три JSON IFCMap побайтово совпадают с текущими вложениями пользователя, парсятся; структура type mapping соответствует GUID-парам в SDK.
- TypeMappingFilePath, ParameterMappingFilePath и LayerMappingFilePath присутствуют в документации присланного SDK.
- TLB и PluginUtility, RstBuilder.exe и StyleTemplate.dll совпадают с актуальными вложениями пользователя.
- Не выполнялись MSBuild, RstBuilder и запуск Renga на Windows. IFC-результат пока не подтверждён.
