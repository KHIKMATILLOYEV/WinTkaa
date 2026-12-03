# Очередь модулей

Порядок и зависимости взяты из MASTER PLAN 1.0. Критерии каждого модуля действуют по мастер-плану. Issue создаётся в целевом репозитории, когда доступен GitHub.

**M01 и M02 завершены.** Проверки M03 пройдены. M04 следует после слияния [PR M03](https://github.com/KHIKMATILLOYEV/WinTkaa/pull/5).

## I. Foundation

| Модуль | Название | Зависимости по плану |
| --- | --- | --- |
| M01 | Audit & baseline | — |
| M02 | Repository & dev environment | M01 |
| M03 | Contracts & application skeleton | M02 |
| M04 | Shell discovery | M03 |
| M05 | Compatibility & adapter laboratory | M04 |
| M06 | Transaction & recovery | M05 |
| M07 | Visual engine base | M06 |
| M08 | Multi-monitor manager | M04,M07 |
| M09 | Event bus & window context | M04,M07 |
| M10 | Auto-hide & system state | M06,M08 |
| M11 | Persistence & migrations | M03,M06 |
| M12 | Resident core & tray | M07–M11 |
| M13 | Studio foundation & localization | M03,M07,M12 |
| M14 | Conflict guard & diagnostics | M06,M12 |
| M15 | Foundation packaging | M12,M13,M14 |
| M16 | Stage I audit & GitHub Alpha | M01–M15 |

## II. Evolution

| Модуль | Название | Зависимости по плану |
| --- | --- | --- |
| M17 | Geometry laboratory | M16 |
| M18 | Geometry engine | M17 |
| M19 | Three-zone engine | M17,M18 |
| M20 | Material engine advanced | M07,M19 |
| M21 | Taskbar elements editor | M18,M19 |
| M22 | Transition engine | M09,M20,M21 |
| M23 | Profile engine v2 | M11,M20,M21 |
| M24 | Visual constructor data model | M19–M23 |
| M25 | Visual constructor UI | M24 |
| M26 | Style Library & 60 presets | M23,M25 |
| M27 | Import/export | M23,M24,M26 |
| M28 | Context detection advanced | M09,M22 |
| M29 | Rules engine | M23,M28 |
| M30 | Adaptive wallpaper engine | M29 |
| M31 | Schedule & automation editor | M29,M30 |
| M32 | Gaming & low-power mode | M22,M28,M29 |
| M33 | Advanced monitor workspace | M08,M25,M29 |
| M34 | Integration & stress QA | M17–M33 |
| M35 | Stage II audit & GitHub Beta | M34 |

## III. Ultimate

| Модуль | Название | Зависимости по плану |
| --- | --- | --- |
| M36 | Brand system | M35 |
| M37 | Design system | M36 |
| M38 | Navigation & dashboard redesign | M37 |
| M39 | 3D Studio renderer | M25,M37 |
| M40 | Motion & microinteractions | M37–M39 |
| M41 | Preset gallery & editor visual polish | M26,M37–M40 |
| M42 | Onboarding, help & accessibility | M37–M41 |
| M43 | Performance & resource audit | M34,M39–M42 |
| M44 | Security, privacy & reliability audit | M06,M14,M27,M43 |
| M45 | Installer & Portable production | M15,M43,M44 |
| M46 | Update manager | M45 |
| M47 | GitHub showcase & documentation | M36,M41,M45 |
| M48 | Release candidate matrix | M43–M47 |
| M49 | Stable release engineering | M48 |
| M50 | Maintenance handoff | M49 |

## Карточка M01 для GitHub

**Цель** — зафиксировать исходное состояние рабочей среды и панели, проверенные референсы и регрессии старого прототипа.

**Зона** — `stage:1`, `area:qa`, `area:docs`, `compatibility`.

**Готовность** — точный build.UBR и версия Explorer, параметры мониторов, исходный замер без WinTkaa и воспроизводимые сценарии R01–R06.

**Проверки и артефакты** — [отчёт M01](test-reports/M01.md), [ADR-001](adr/ADR-001-independent-core.md), [методика Windows QA](qa/windows-baseline.md).

GitHub issue и PR ожидают существования доступного целевого репозитория.

## Карточка M02 для GitHub



**Цель** — воспроизводимая сборка Core и Studio из чистого checkout.



**Зона** — `stage:1`, `area:core`, `area:ui`, `area:qa`.



**Готовность** — сборка и smoke Debug/Release на Windows x64, проверка игнорирования локальных данных, закреплённые SDK и NuGet lock.



**Проверки и артефакты** — [отчёт M02](test-reports/M02.md), [руководство по сборке](development.md).
