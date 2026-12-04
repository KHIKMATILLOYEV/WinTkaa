# Сборка и проверка WinTkaa

## Проверка инструментов

Откройте 64-битный PowerShell в корне исходников, рядом с `global.json`. Команда покажет доступные и недостающие инструменты.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\bootstrap.ps1
```

Проверка не устанавливает инструменты и не изменяет PATH. Устанавливайте только недостающие компоненты, если собираете исходники локально.

| Инструмент | Требование |
| --- | --- |
| Git | Git for Windows с командой `git` в PATH |
| Visual Studio | Visual Studio 2022 или Build Tools 2022, рабочая нагрузка **Desktop development with C++**, компонент **MSVC v143 x64/x86**. [Microsoft](https://learn.microsoft.com/en-us/visualstudio/install/install-visual-studio?view=vs-2022) |
| Windows SDK | SDK ветки 26100, установленная папка набора инструментов `10.0.26100.0`. [Microsoft](https://learn.microsoft.com/en-us/windows/apps/windows-sdk/downloads) |
| CMake и CTest | 3.31.6 или новее. Скрипт проверяет PATH и комплект Visual Studio. [Kitware](https://cmake.org/download/) |
| .NET SDK | **10.0.404 x64**. Более старый SDK применяется к другим проектам параллельно. Версия для WinTkaa закреплена в `global.json`. [Microsoft](https://dotnet.microsoft.com/en-us/download/dotnet/10.0) |

## Чистый checkout

Откройте PowerShell в папке, где будет новая рабочая копия.

```powershell
git clone -b develop https://github.com/KHIKMATILLOYEV/WinTkaa.git
Set-Location .\WinTkaa
```

Для проверки рабочей ветки замените `develop` в команде на имя ветки PR.

## Сборка и тесты

Из корня checkout выполните команды по порядку. При первой ошибке остановитесь и сохраните сообщение.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -Configuration Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\test.ps1 -Configuration Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -Configuration Release
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\test.ps1 -Configuration Release
```

Core находится в `out\native\windows-x64\src\core\<Debug или Release>\WinTkaa.Core.exe` и выводит `WinTkaa.Core M02`. Studio находится в `src\studio\bin\<Debug или Release>\net10.0-windows\win-x64\WinTkaa.exe` и открывает редактор. Скрипт сборки копирует Core рядом со Studio. Дымовой запуск проверяет редактор за пределами рабочей области, запускает Core и проверяет IPC. CTest и `dotnet test` проверяют протокол, неправильные данные и дедлайн. Сценарии M01 и правила `.gitignore` тоже запускаются.

## CI

`.github/workflows/ci.yml` запускает те же команды на `windows-2022` для Debug и Release. Образ содержит Visual Studio 2022/v143. [GitHub Actions](https://github.com/KHIKMATILLOYEV/WinTkaa/actions) Локальные результаты и ограничения записаны в [отчёте M03](test-reports/M03.md).

## Визуальный предпросмотр Studio

Windows CI публикует автономный архив `WinTkaa-Studio-Preview-Windows-x64` и снимки `WinTkaa-Studio-Captures`. Распакуйте архив целиком и запустите `WinTkaa.exe`. Для автономной сборки отдельная установка .NET не требуется.

«Редактор» показывает материалы, геометрию, цвет, непрозрачность и видимость иконок отдельно для каждой зоны. Адаптивный материал меняет оттенок при смене фона предпросмотра. Строка под дисплеем показывает панель крупным планом. Щелчок по зоне панели открывает её параметры. В 3D модель можно поворачивать мышью или ползунком. Формат предпросмотра следует разрешению дисплея. В настройках доступны форматы 16:9, 21:9 и 9:16, два уровня детализации 3D и уменьшение движения. `Ctrl+Z` и `Ctrl+Y` отменяют и повторяют изменения текущего дисплея. Вкладка «История» позволяет вернуться к одной из последних версий черновика в текущем сеансе.

«Дисплеи» показывает отдельные черновики и позволяет копировать стиль из выбранного дисплея. Синхронный предпросмотр использует общий черновик и сохраняет отдельные настройки для возврата к раздельному редактированию. «Профили» сохраняет именованные наборы черновиков всех дисплеев, режим синхронизации, фон и формат предпросмотра. Профили переносятся в файлах `.wintkaa-profile.json`. При загрузке Studio сопоставляет дисплеи по идентификатору, затем по разрешению, затем по порядку. Черновики, профили, тема, язык и пользовательские пресеты сохраняются в `%LOCALAPPDATA%\WinTkaa\Studio\preferences.json`. Экспорт и импорт переносят один пресет в формате `.wintkaa.json`. Меню пользовательского пресета в галерее позволяет переименовать или удалить его. Кнопка с камерой сохраняет текущий предпросмотр в PNG.

Core подключается в режиме симуляции. Параметры редактора влияют на предпросмотр Studio.

## Диагностика Explorer M04

Запускайте из обычного интерактивного сеанса Windows 11. У собранного `WinTkaa.Core.exe` есть два режима чтения.

- `--discover-taskbars` печатает один JSON-снимок.
- `--watch-taskbars` печатает первый снимок и затем по одной строке JSON при изменениях. Для выхода нажмите Ctrl+C.

`monitors` содержит логические дисплеи, их границы в пикселях, признак основного и `targetDevicePaths` из DisplayConfig. Core запрашивает активные пути с поддержкой виртуальных режимов. При дублировании несколько путей могут иметь одно начало координат рабочего стола. Core сначала сопоставляет путь по имени GDI, затем по координатам источника, если подходит ровно один монитор. `displayConfigPathCount` показывает число полученных активных путей. `displayConfigComplete` истинно, когда все пути сопоставлены и все идентификаторы соответствующих физических целей получены. При неполных данных смотрите также `displayConfigError` и `monitorsEnumerated`. Пути устройств относятся к локальной диагностике.

`taskbars` содержит HWND, роль, границы, DPI окна и имя логического дисплея из того же снимка. При отсутствии пересечения с монитором или смене топологии поле `monitor` может быть равно `null`. `explorer` содержит PID, идентификатор сеанса и время создания процесса в формате FILETIME. `shellStatus` сообщает, удалось ли получить проверенные окна Explorer. Пустой список допустим, например при запуске в CI или во время перезапуска оболочки. При недоступности уведомлений сеанса наблюдатель пишет причину в stderr и продолжает получать остальные события.

[Сценарии проверки M04](test-reports/M04.md)
