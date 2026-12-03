# Продолжение WinTkaa

M01 и M02 закрыты. M03 прошёл локальные и Windows-проверки. [PR №5](https://github.com/KHIKMATILLOYEV/WinTkaa/pull/5) направлен в `develop`.

1. [Контракт v1](../docs/protocol.md) и [ADR-002](../docs/adr/ADR-002-native-managed-contract.md) определяют границы Core/Studio.
2. [Отчёт M03](../docs/test-reports/M03.md) хранит проверки. В [Windows CI](https://github.com/KHIKMATILLOYEV/WinTkaa/actions/runs/47179790546) Debug и Release подтвердили запуск отдельных процессов и обмен по Named Pipe.
3. Начинать M04 после слияния PR №5 из `origin/develop`. Перечитывать [архитектуру](../docs/architecture.md) и [очередь](../docs/backlog.md). Scope M04 — read-only обнаружение панелей и сопоставление с мониторами. Режим Studio с демонстрационными мониторами сохраняется.
