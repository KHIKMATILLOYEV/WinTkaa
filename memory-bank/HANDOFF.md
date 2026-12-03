# Продолжение WinTkaa

Открыть MASTER PLAN 1.0 и этот коммит ветки `feat/M01-audit-baseline`. Если из архива доступен Git bundle, восстановить рабочее дерево в новой папке командой `git clone -b feat/M01-audit-baseline WinTkaa-M01.git.bundle WinTkaa-Resume`. Отдельная копия оригинального мастер-плана лежит в `reference/WINTKAA_MASTER_PLAN.txt` внутри архива поставки.

Текущее состояние — **M01 / Foundation / Windows QA Pending**. Архив прежнего WPF-проекта и исторические варианты описаны в [аудите](../docs/research/prototype-audit.md). Этот пакет содержит исходники нового диагностического инструмента, документацию и историю коммита M01.

1. Получить `WinTkaa-Windows-Baseline.json` и ручные результаты по [Windows baseline](../docs/qa/windows-baseline.md).
2. Проверить точный build.UBR, версию Explorer и топологию, см. M01-W01–W04 в [отчёте](../docs/test-reports/M01.md). Для пересылки наружу убрать личные сведения. Обновить отчёт, совместимость, changelog и memory-bank.
3. При достаточных данных закрыть gate M01. Затем начать M02 в порядке master plan, проверить целевой GitHub-репозиторий и отправить исходники. Публикация и дальнейшие модули пока ожидают.
