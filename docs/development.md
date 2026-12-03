# Сборка и проверка M02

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

Если вы получили ZIP, откройте внешнюю папку архива, где лежит `WinTkaa-M02.git.bundle`. Создайте новую рабочую папку из Git-истории.

```powershell
git clone -b feat/M02-dev-environment .\WinTkaa-M02.git.bundle .\WinTkaa-M02-Dev
Set-Location .\WinTkaa-M02-Dev
```

Для GitHub после публикации используется обычный `git clone` с нужной веткой.

## Сборка и тесты

Из корня checkout выполните команды по порядку. При первой ошибке остановитесь и сохраните сообщение.

```powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -Configuration Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\test.ps1 -Configuration Debug
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\build.ps1 -Configuration Release
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\tools\test.ps1 -Configuration Release
```

Core находится в `out\native\windows-x64\src\core\<Debug или Release>\WinTkaa.Core.exe` и выводит `WinTkaa.Core M02`. Studio находится в `src\studio\bin\<Debug или Release>\net10.0-windows\win-x64\WinTkaa.exe` и открывает окно проверки WPF. Тест `--smoke-test` создаёт окно без показа, проверяет инициализацию XAML и возвращает код результата. CTest проверяет вывод и успешный выход Core. Тесты также проверяют расчёт замера M01 и правила `.gitignore`.

## CI

`.github/workflows/ci.yml` запускает те же команды на `windows-2022` для Debug и Release. Образ содержит Visual Studio 2022/v143. [GitHub Actions](https://github.com/KHIKMATILLOYEV/WinTkaa/actions) Локальные результаты и ограничения записаны в [отчёте M02](test-reports/M02.md).
