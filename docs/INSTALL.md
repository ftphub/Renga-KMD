# Установка и обновление

**Проверенная среда:** Renga Professional 9.4.34553.0, API 2.51, Windows x64, .NET 8 Desktop Runtime x64. Готовая DLL не требует Visual Studio.

1. Получите `RengaKMD_v1.5.0_INSTALL.zip` у автора или в Releases после публикации. Закройте Renga.
2. Распакуйте и скопируйте папку `RengaKMD.Lab` в `C:\Program Files\Renga Professional\Plugins\` (при иной установке — в её Plugins). При необходимости права администратора. Старую папку предварительно сохраните отдельно.
3. Проверьте вложенность: `Plugins\RengaKMD.Lab\RengaKMD.Lab.rndesc` и `RengaKMD.Lab.dll`; папки Assets, Fasteners, STDL_Library, ConnectionCatalog, Fixtures, IFCMap, Reference. Не смешивайте версии.
4. Запустите Renga, откройте локальную модель, нажмите кнопку КМД. В заголовке — 1.5.0 PRE-RELEASE. Дескриптор 1.5.0.0. Для проверки используйте пустой проект и галерею девяти примеров.

При обновлении и удалении не трогайте `%LOCALAPPDATA%\RengaKMD.Lab`: там пользовательские STEP, JSON, Drawing-Manifests, настройки и отчёты. Удаление установленной папки при закрытой Renga удаляет подключаемый модуль, а не созданные им объекты в RNP.

Если кнопка не появилась, проверьте дескриптор (четыре числа версии), DLL, требования SDK и журнал Renga. См. [руководство](USER_GUIDE.md).
