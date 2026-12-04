// SPDX-License-Identifier: GPL-3.0-only
#include <iostream>
#include <string_view>

#ifdef _WIN32
#include "ipc/PipeServer.hpp"
#include "ipc/Protocol.hpp"
#include "shell/ShellDiscovery.hpp"
#include "shell/TaskbarInspection.hpp"
#endif

#if !defined(_M_X64) && !defined(__x86_64__)
#error WinTkaa.Core requires an x64 target.
#endif

int main(int argc, char* argv[])
{
    if (argc == 1)
    {
        std::cout << "WinTkaa.Core M02\n";
        return 0;
    }
#ifdef _WIN32
    if (argc == 2 && std::string_view(argv[1]) == "--discover-taskbars")
        return wintkaa::run_shell_discovery(false);
    if (argc == 2 && std::string_view(argv[1]) == "--watch-taskbars")
        return wintkaa::run_shell_discovery(true);
    if (argc == 2 && std::string_view(argv[1]) == "--inspect-taskbars")
        return wintkaa::run_taskbar_inspection();
    if (argc == 3 && std::string_view(argv[1]) == "--mock-pipe")
        return wintkaa::run_core_pipe(argv[2], wintkaa::CoreMode::mock);
    if (argc == 3 && std::string_view(argv[1]) == "--desktop-pipe")
        return wintkaa::run_core_pipe(argv[2], wintkaa::CoreMode::desktop);
#else
    static_cast<void>(argv);
#endif
    std::cerr << "Unsupported Core arguments.\n";
    return 2;
}
