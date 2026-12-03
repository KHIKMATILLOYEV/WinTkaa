# Ошибки и блокирующие условия

- **Путь к сборщику.** Внешняя папка распакованного архива содержит вложенный каталог `WinTkaa`. Для запуска из внешней папки нужен путь `.\WinTkaa\tools\qa\Collect-Baseline.ps1`. Последующий запуск сформировал валидный отчёт. При новом сообщении об ошибке нужен её фактический текст.
- **Старый прототип.** Список причин и непроверенных гипотез находится в [аудите](../docs/research/prototype-audit.md). Точный источник задержки на второй панели неизвестен.
- **Первый Windows CI.** Образ с меткой `windows-2025` выдал Visual Studio 2026. VS 2022/v143 требуется по preset. CI переведён на `windows-2022`. [Первый лог](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47171917921)
- **Второй Windows CI.** Bootstrap не выбрал VS 2022 в `windows-2022`, хотя документация конкретного образа подтверждает её наличие. Поиск теперь обрабатывает JSON списка установок и проверяет `cl.exe` и MSBuild. [Второй лог](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47172330181)
- **Третий Windows CI.** `vswhere` вернул пустой список. Добавлен независимый поиск в каталогах Visual Studio 2022 с проверкой файлов компилятора и MSBuild. [Третий лог](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47172932239)
- **Четвёртый Windows CI.** MSVC, WPF и проверки прошли. Windows PowerShell передал GitHub Actions ожидаемый код 1 последней команды `git check-ignore`. Тест теперь завершает процесс с кодом 0 после всех утверждений. Поведение обёртки воспроизведено локально. [Четвёртый лог](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47173423527)

- **M03, первый Windows CI.** Дымовой запуск получил `TransportUnavailable` после запуска Core. Нативный код назначал владельцем `TokenUser`, Windows-реализация `CurrentUserOnly` в .NET сверяет `TokenOwner`. Использован согласованный владелец, добавлена независимая сверка PID. [Первый прогон](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47178815457)
