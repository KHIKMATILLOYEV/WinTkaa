# Продолжение WinTkaa

M01–M03 закрыты. [PR M03](https://github.com/KHIKMATILLOYEV/WinTkaa/pull/5) влит в `develop`. [Прогон после слияния](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47181456773) прошёл в Debug и Release.

1. В M04 диагностические команды Core читают окна Explorer, сопоставляют их с логическими дисплеями и выводят пути целей DisplayConfig. [Архитектура](../docs/architecture.md) и [команды](../docs/development.md#диагностика-explorer-m04).
2. [Черновой PR №7](https://github.com/KHIKMATILLOYEV/WinTkaa/pull/7) направлен в `develop`. [Windows CI для M04](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47222791881) прошёл в Debug и Release. Остаётся матрица M04-W02/W03 на интерактивной Windows 11 по [отчёту M04](../docs/test-reports/M04.md).
3. Перейти к M05 после закрытия критериев M04. Порядок модулей зафиксирован в [очереди](../docs/backlog.md).
