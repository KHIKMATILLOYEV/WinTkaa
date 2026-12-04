// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <optional>
#include <span>
#include <string>
#include <vector>
#include <windows.h>

namespace wintkaa::shell
{
struct Monitor
{
    HMONITOR handle;
    MONITORINFOEXW info;
};

struct DisplayPath
{
    std::wstring source;
    std::optional<POINTL> source_position;
    std::string target;
};

struct DisplayTargets
{
    std::vector<std::string> paths;
    bool complete = true;
};

std::vector<DisplayTargets> match_display_targets(std::span<const Monitor> monitors,
    std::span<const DisplayPath> paths);
}
