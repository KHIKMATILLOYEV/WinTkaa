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

struct TaskbarXamlHosts
{
    unsigned int content_bridge = 0;
    unsigned int child_site_bridge = 0;
    bool partial = false;
};

std::optional<ExplorerGeneration> current_explorer_generation();
std::string_view taskbar_role(HWND window);
TaskbarXamlHosts count_taskbar_xaml_hosts(HWND panel, DWORD expected_owner);
nlohmann::json discover_taskbars();
int run_shell_discovery(bool watch);
}
