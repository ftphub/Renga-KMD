# 0.2.2 — Local project preflight fix

Причина: условие `!p.Shared && !app.ConnectedToServer` в FullLab, NativeCore и Diagnostics. SDK 2.51 (Docs/interface_i_project.html, Docs/interface_i_application.html) различает статус совместного доступа проекта и подключения приложения к серверу.

| Shared | ConnectedToServer | Допуск по режиму совместной работы |
|---|---|---|
| false | false | разрешён |
| false | true | разрешён |
| true | false | запрещён |
| true | true | запрещён |

Остальные проверки (открытый проект, активная операция, 3D-вид) сохранены. Подключение к серверу не меняется. При отказе PRECHECK формируется ZIP (report.txt и журналы), если каталог доступен. Тесты не стартуют. Проверено статически; Windows COM/компиляция не выполнены. Все 139 сценариев 0.2.1 сохранены.
