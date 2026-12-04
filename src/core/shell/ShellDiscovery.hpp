// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <cstdint>
#include <optional>
#include <string_view>
#include <windows.h>
#include <nlohmann/json_fwd.hpp>

namespace wintkaa
{
struct ExplorerGeneration
{
    DWORD pid;
    DWORD session_id;
    std::uint64_t creation_file_time;

    bool operator==(const ExplorerGeneration&) const = default;
};

std::optional<ExplorerGeneration> current_explorer_generation();
std::string_view taskbar_role(HWND window);
nlohmann::json discover_taskbars();
int run_shell_discovery(bool watch);
}
