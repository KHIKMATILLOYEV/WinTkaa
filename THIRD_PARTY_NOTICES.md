# Сторонние компоненты

M02 использует стандартную библиотеку C++ с MSVC и платформу .NET/WPF. В репозиторий не включены сторонние исходники и двоичные библиотеки. NuGet-пакеты приложения отсутствуют, список зафиксирован в [packages.lock.json](src/studio/packages.lock.json). .NET SDK и пакеты платформы для сборки берутся из установленного SDK или официального NuGet.

| Источник | Как используется |
| --- | --- |
| [.NET](https://github.com/dotnet/runtime) и [WPF](https://github.com/dotnet/wpf) | Платформа для сборки и запуска Studio. Тестовая сборка требует отдельного установленного .NET Desktop Runtime. |
| [Git](https://git-scm.com/), [CMake](https://cmake.org/), [Microsoft Build Tools](https://visualstudio.microsoft.com/) и [Windows SDK](https://learn.microsoft.com/en-us/windows/apps/windows-sdk/downloads) | Инструменты сборки. |
| [GitHub Actions checkout](https://github.com/actions/checkout) и [setup-dotnet](https://github.com/actions/setup-dotnet) | CI-действия, закреплённые на проверенных Git SHA. |

Перед поставкой runtime в составе дистрибутива перечень необходимо сверить с его фактическим содержимым. Референсы из [исследования](docs/research/upstream.md) не являются зависимостями WinTkaa.
