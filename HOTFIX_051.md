# 0.5.1 — исправление сборки 0.5.0

Журнал Visual Studio: пять ошибок и три предупреждения, Release x64.

- WorkbenchCore.cs: SelectCandidate и Batch передают явные int[] вместо выражений коллекций с целевым типом System.Array. Остальные SetSelectedObjects используют массивы/ToArray.
- WorkbenchWindow.cs: Jump использует System.Windows.Controls.Primitives.ButtonBase.ClickEvent, исключая конфликт с методом BetaWindow.Button.
- CustomNodeCore.cs: ValidateCustom проверяет null явными условиями с throw, сохраняя прежние диапазоны, тексты ошибок и правила проверки. Это позволяет nullable flow analysis видеть гарантии.
- Номер версии в заголовках и сборке: 0.5.1. Дескриптор Renga не менялся.
- Новые функции не добавлялись; прежние 185 тестов сохранены. Исходная проверенная версия 0.4.0: 115 PASS, 37 OBSERVE, 0 FAIL, 17 SKIP.

Статическая проверка: отсутствие вызовов SetSelectedObjects([...), отсутствие неоднозначного Button.ClickEvent, XML проекта, сверка исходного архива и состава тестов. Компилятор Windows/Visual Studio и Renga недоступны; повторная сборка, отсутствие предупреждений и выполнение новых сценариев не подтверждены.

Сборка: Release | x64, заменить всю папку модуля при закрытой Renga, открыть чистую копию Reference/KMD_reference.rnp, запустить «Проверить всё». При ошибке прислать журнал сборки либо ZIP диагностики.
