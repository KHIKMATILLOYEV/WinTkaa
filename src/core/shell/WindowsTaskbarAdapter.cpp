// SPDX-License-Identifier: GPL-3.0-only
#include "WindowsTaskbarAdapter.hpp"
#include "ShellDiscovery.hpp"

#include <algorithm>
#include <array>
#include <bcrypt.h>
#include <nlohmann/json.hpp>
#include <shellapi.h>
#include <unordered_map>

namespace wintkaa
{
namespace
{
using nlohmann::json;

struct DpiContext
{
    DPI_AWARENESS_CONTEXT previous = SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);

    ~DpiContext()
    {
        if (previous)
            SetThreadDpiAwarenessContext(previous);
    }
};

std::string display_id(const json& monitor, const std::string& gdi_name)
{
    auto paths = monitor.at("targetDevicePaths").get<std::vector<std::string>>();
    if (monitor.at("displayConfigComplete") != true || paths.empty())
        return "win-source:" + gdi_name;

    std::ranges::sort(paths);
    std::string input;
    for (const auto& path : paths)
    {
        input += path;
        input += '\0';
    }

    std::array<UCHAR, 32> hash{};
    if (BCryptHash(BCRYPT_SHA256_ALG_HANDLE, nullptr, 0, reinterpret_cast<UCHAR*>(input.data()),
        static_cast<ULONG>(input.size()), hash.data(), static_cast<ULONG>(hash.size())) != 0)
        return "win-source:" + gdi_name;

    constexpr char hex[] = "0123456789abcdef";
    std::string id = "win-display:";
    for (const UCHAR value : hash)
    {
        id += hex[value >> 4];
        id += hex[value & 0x0F];
    }
    return id;
}
}

DesktopSnapshot WindowsTaskbarAdapter::desktop_snapshot() const
{
    const DpiContext dpi;
    if (!dpi.previous)
        return {};

    const auto before = current_explorer_generation();
    const auto snapshot = discover_taskbars();
    DesktopSnapshot desktop;
    std::unordered_map<std::string, std::string> display_ids;
    for (const auto& monitor : snapshot.at("monitors"))
    {
        const auto name = monitor.at("gdiDevice").get<std::string>();
        const auto& bounds = monitor.at("bounds");
        const int width = bounds.at("right").get<int>() - bounds.at("left").get<int>();
        const int height = bounds.at("bottom").get<int>() - bounds.at("top").get<int>();
        if (name.empty() || width <= 0 || height <= 0)
            continue;
        auto id = display_id(monitor, name);
        const auto used = [&](const MonitorSnapshot& prior) { return prior.id == id; };
        if (std::ranges::any_of(desktop.monitors, used))
            id = "win-source:" + name;
        display_ids.emplace(name, id);
        desktop.monitors.push_back({id, name, monitor.at("primary").get<bool>(), width, height});
    }

    if (!before || snapshot.at("shellStatus") != "ready" || current_explorer_generation() != before)
        return desktop;

    bool has_primary = false;
    for (const auto& panel : snapshot.at("taskbars"))
    {
        const auto role = panel.at("role").get<std::string>();
        has_primary = has_primary || role == "primary";
        const auto& monitor = panel.at("monitor");
        if (!monitor.is_string())
            continue;
        const auto found = display_ids.find(monitor.get_ref<const std::string&>());
        if (found != display_ids.end())
            desktop.taskbars.push_back({found->second, role, panel.at("dpi").get<unsigned int>()});
    }
    if (has_primary)
    {
        APPBARDATA state{};
        state.cbSize = sizeof(state);
        desktop.auto_hide = (SHAppBarMessage(ABM_GETSTATE, &state) & ABS_AUTOHIDE) != 0;
    }

    if (current_explorer_generation() != before)
    {
        desktop.taskbars.clear();
        desktop.auto_hide.reset();
    }
    return desktop;
}
}
