# Сторонние компоненты

M03 использует C++/MSVC и .NET/WPF. CMake проверяет SHA-256 архивов зависимостей. NuGet-пакеты из официального источника закреплены в [lock Studio](src/studio/packages.lock.json) и [lock тестов](tests/managed/packages.lock.json).

| Источник | Как используется |
| --- | --- |
| [.NET](https://github.com/dotnet/runtime) и [WPF](https://github.com/dotnet/wpf) | Платформа для сборки и запуска Studio. Тестовая сборка требует отдельного установленного .NET Desktop Runtime. |
| [Git](https://git-scm.com/), [CMake](https://cmake.org/), [Microsoft Build Tools](https://visualstudio.microsoft.com/) и [Windows SDK](https://learn.microsoft.com/en-us/windows/apps/windows-sdk/downloads) | Инструменты сборки. |
| [GitHub Actions checkout](https://github.com/actions/checkout) и [setup-dotnet](https://github.com/actions/setup-dotnet) | CI-действия, закреплённые на проверенных Git SHA. |

| [JSON for Modern C++ 3.12.0](https://github.com/nlohmann/json/blob/55f93686c01528224f448c19128836e7df245f72/LICENSE.MIT) | MIT, © 2013–2025 Niels Lohmann. Чтение и запись JSON в Core. |
| [CommunityToolkit.Mvvm 8.4.2](https://www.nuget.org/packages/CommunityToolkit.Mvvm/8.4.2) | MIT. Привязки данных и асинхронная команда Studio. |
| [GoogleTest 1.17.0](https://github.com/google/googletest/blob/52eb8108c5bdec04579160ae17225d66034bd723/LICENSE) | BSD-3-Clause. Нативные тесты. |
| [xUnit v3 3.2.2](https://www.nuget.org/packages/xunit.v3/3.2.2), [адаптер 4.0.1](https://www.nuget.org/packages/xunit.runner.visualstudio/4.0.1) и [Microsoft.NET.Test.Sdk 18.12.0](https://www.nuget.org/packages/Microsoft.NET.Test.Sdk/18.12.0) | Apache-2.0 для xUnit и MIT для Test SDK. Управляемые тесты. |

Перед поставкой runtime в составе дистрибутива перечень необходимо сверить с его фактическим содержимым. Референсы из [исследования](docs/research/upstream.md) не являются зависимостями WinTkaa.
