// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <string_view>
#include <windows.h>
#include <nlohmann/json_fwd.hpp>

namespace wintkaa
{
std::string_view taskbar_role(HWND window);
nlohmann::json discover_taskbars();
int run_shell_discovery(bool watch);
}
