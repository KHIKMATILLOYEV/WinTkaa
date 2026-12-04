# Тестирование

История проверок — [M01](../docs/test-reports/M01.md).

- Синтаксис и тесты диагностического скрипта — `pwsh -NoProfile -File tests/qa/Test-CollectBaseline.ps1`. На Linux x64 с PowerShell 7.5.4 прошли 11 утверждений.
- Форматирование и конфликты — `git diff --cached --check`. Локальные ссылки документации сверяются с файлами. Список M01–M50 и зависимости сверяются с приложенным мастер-планом.
- История исходников — `git bundle verify WinTkaa-M01.git.bundle`, новый `git clone -b feat/M01-audit-baseline` из bundle и `git fsck --strict`.
- Точная версия Windows, расположение дисплеев и измерение CPU Explorer — PASS по отчёту пользователя. Автоскрытие и закрытие Блокнота — штатное поведение по наблюдению пользователя. Точные задержки и число повторов неизвестны. Шаги по [методике Windows](../docs/qa/windows-baseline.md).
- Для M02 подтверждены два CTest-прогона на Linux, создание двух Windows x64 WPF-сборок и статическая проверка GitHub Actions. Команды и статусы — [M02](../docs/test-reports/M02.md).
- Для M02 подтверждены сборка MSVC и дымовые тесты Core и Studio на Windows Server 2022 x64 в Debug и Release. [Успешный прогон](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47174231013)

- M03 проверяет совместимость версий, ошибки данных, кадрирование и таймаут. Windows CI проверяет процесс Core и три ответа для Studio. [M03](../docs/test-reports/M03.md)
- M03 прошёл сквозной тест на Windows Server 2022 x64. Core и Studio обменялись тремя сообщениями в демонстрационном режиме, 13 xUnit-тестов в каждой конфигурации прошли. [Прогон](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47179790546)

- M04 прошёл Windows CI в Debug и Release на `bfac9b5`. Два новых CTest проверяют снимок и запуск Core с `--discover-taskbars`. Сценарии для Windows 11 и пределы проверки записаны в [M04](../docs/test-reports/M04.md).
