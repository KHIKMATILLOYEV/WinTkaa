// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ShellDiscovery.hpp"
#include "shell/DisplayTopology.hpp"

#include <algorithm>
#include <cstdint>
#include <cwchar>
#include <iterator>
#include <memory>
#include <string>
#include <utility>
#include <vector>
#include <nlohmann/json.hpp>

namespace wintkaa
{
namespace
{
using nlohmann::json;
using shell::DisplayPath;
using shell::DisplayTargets;
using shell::Monitor;

std::string utf8(const std::wstring& value)
{
    if (value.empty())
        return {};

    const auto length = static_cast<int>(value.size());
    const int bytes = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, value.data(), length,
        nullptr, 0, nullptr, nullptr);
    if (bytes == 0)
        return {};

    std::string result(static_cast<std::size_t>(bytes), '\0');
    if (!WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, value.data(), length,
        result.data(), bytes, nullptr, nullptr))
        return {};
    return result;
}

bool equal_windows_name(const wchar_t* left, const wchar_t* right)
{
    return CompareStringOrdinal(left, -1, right, -1, TRUE) == CSTR_EQUAL;
}

struct ProcessCloser
{
    void operator()(HANDLE process) const { CloseHandle(process); }
};

using ProcessHandle = std::unique_ptr<void, ProcessCloser>;

DWORD window_process_id(HWND window)
{
    DWORD pid = 0;
    GetWindowThreadProcessId(window, &pid);
    return pid;
}

struct HostEnumeration
{
    HWND panel;
    DWORD expected_owner;
    unsigned int inspected = 0;
    TaskbarXamlHosts counts{};
};

BOOL CALLBACK count_xaml_host(HWND window, LPARAM parameter)
{
    auto& hosts = *reinterpret_cast<HostEnumeration*>(parameter);
    constexpr unsigned int window_limit = 256;
    if (hosts.inspected == window_limit)
    {
        hosts.counts.partial = true;
        return FALSE;
    }
    ++hosts.inspected;
    if (window_process_id(window) != hosts.expected_owner || GetAncestor(window, GA_ROOT) != hosts.panel)
        return TRUE;

    wchar_t name[128]{};
    const int length = GetClassNameW(window, name, static_cast<int>(std::size(name)));
    if (length <= 0)
        return TRUE;
    const auto value = std::wstring_view(name, static_cast<std::size_t>(length));
    if (value == L"Windows.UI.Composition.DesktopWindowContentBridge")
        ++hosts.counts.content_bridge;
    if (value == L"Microsoft.UI.Content.DesktopChildSiteBridge")
        ++hosts.counts.child_site_bridge;
    return TRUE;
}

ProcessHandle open_explorer(DWORD pid)
{
    ProcessHandle process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid));
    if (!process)
        return {};

    wchar_t windows[MAX_PATH]{};
    const auto windows_length = GetSystemWindowsDirectoryW(windows, static_cast<UINT>(std::size(windows)));
    if (windows_length == 0 || windows_length >= std::size(windows))
        return {};

    const std::wstring expected = std::wstring(windows) + L"\\explorer.exe";
    std::wstring image(32768, L'\0');
    auto length = static_cast<DWORD>(image.size());
    if (!QueryFullProcessImageNameW(process.get(), 0, image.data(), &length))
        return {};
    image.resize(length);
    if (!equal_windows_name(image.c_str(), expected.c_str()))
        return {};
    return process;
}

std::optional<ExplorerGeneration> read_explorer_generation(DWORD pid)
{
    const auto process = open_explorer(pid);
    DWORD session = 0;
    DWORD current_session = 0;
    FILETIME created{}, exited{}, kernel{}, user{};
    if (!process || !ProcessIdToSessionId(pid, &session) ||
        !ProcessIdToSessionId(GetCurrentProcessId(), &current_session) || session != current_session ||
        !GetProcessTimes(process.get(), &created, &exited, &kernel, &user))
        return std::nullopt;

    const auto start_time = (static_cast<std::uint64_t>(created.dwHighDateTime) << 32) |
        created.dwLowDateTime;
    return ExplorerGeneration{pid, session, start_time};
}

std::optional<POINTL> source_position(const DISPLAYCONFIG_PATH_INFO& path,
    std::span<const DISPLAYCONFIG_MODE_INFO> modes)
{
    const bool virtual_mode = (path.flags & DISPLAYCONFIG_PATH_SUPPORT_VIRTUAL_MODE) != 0;
    const UINT32 index = virtual_mode ? path.sourceInfo.sourceModeInfoIdx : path.sourceInfo.modeInfoIdx;
    const UINT32 invalid_index = virtual_mode ? DISPLAYCONFIG_PATH_SOURCE_MODE_IDX_INVALID
        : DISPLAYCONFIG_PATH_MODE_IDX_INVALID;
    if (index == invalid_index || index >= modes.size() || modes[index].infoType != DISPLAYCONFIG_MODE_INFO_TYPE_SOURCE)
        return std::nullopt;
    return modes[index].sourceMode.position;
}

LONG read_display_paths(std::vector<DisplayPath>& paths)
{
    constexpr UINT32 flags = QDC_ONLY_ACTIVE_PATHS | QDC_VIRTUAL_MODE_AWARE;
    std::vector<DISPLAYCONFIG_PATH_INFO> active;
    std::vector<DISPLAYCONFIG_MODE_INFO> modes;
    LONG status = ERROR_INSUFFICIENT_BUFFER;
    // Topology can change between sizing and querying the arrays.
    for (int attempt = 0; attempt < 3 && status == ERROR_INSUFFICIENT_BUFFER; ++attempt)
    {
        UINT32 path_count = 0;
        UINT32 mode_count = 0;
        status = GetDisplayConfigBufferSizes(flags, &path_count, &mode_count);
        if (status != ERROR_SUCCESS)
            break;
        if (path_count == 0)
            return ERROR_SUCCESS;

        active.resize(path_count);
        modes.resize(std::max<UINT32>(mode_count, 1));
        status = QueryDisplayConfig(flags, &path_count, active.data(), &mode_count, modes.data(), nullptr);
        if (status == ERROR_SUCCESS)
        {
            active.resize(path_count);
            modes.resize(mode_count);
        }
    }

    if (status != ERROR_SUCCESS)
        return status;

    for (const auto& path : active)
    {
        DISPLAYCONFIG_SOURCE_DEVICE_NAME source{};
        source.header = {DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME, sizeof(source),
            path.sourceInfo.adapterId, path.sourceInfo.id};
        const LONG source_status = DisplayConfigGetDeviceInfo(&source.header);
        const auto position = source_position(path, modes);
        if (source_status != ERROR_SUCCESS && !position)
            status = source_status;

        DISPLAYCONFIG_TARGET_DEVICE_NAME target{};
        target.header = {DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME, sizeof(target),
            path.targetInfo.adapterId, path.targetInfo.id};
        std::string device_path;
        if (DisplayConfigGetDeviceInfo(&target.header) == ERROR_SUCCESS)
            device_path = utf8(target.monitorDevicePath);
        paths.push_back({source_status == ERROR_SUCCESS ? source.viewGdiDeviceName : L"",
            position, std::move(device_path)});
    }

    return status;
}

BOOL CALLBACK collect_monitor(HMONITOR monitor, HDC, LPRECT, LPARAM data) noexcept
{
    auto& monitors = *reinterpret_cast<std::vector<Monitor>*>(data);
    MONITORINFOEXW info{};
    info.cbSize = sizeof(info);
    if (!GetMonitorInfoW(monitor, reinterpret_cast<MONITORINFO*>(&info)))
        return FALSE;

    try
    {
        monitors.push_back({monitor, info});
        return TRUE;
    }
    catch (...)
    {
        return FALSE;
    }
}

json bounds(const RECT& rect)
{
    return {{"left", rect.left}, {"top", rect.top}, {"right", rect.right}, {"bottom", rect.bottom}};
}

json monitor_details(const Monitor& monitor, DisplayTargets targets)
{
    const auto& info = monitor.info;
    return {
        {"gdiDevice", utf8(info.szDevice)},
        {"primary", (info.dwFlags & MONITORINFOF_PRIMARY) != 0},
        {"bounds", bounds(info.rcMonitor)},
        {"displayConfigComplete", targets.complete},
        {"targetDevicePaths", std::move(targets.paths)},
    };
}

struct TaskbarWindows
{
    DWORD explorer_pid;
    std::vector<HWND> handles;
};

BOOL CALLBACK collect_taskbar(HWND window, LPARAM data) noexcept
{
    auto& windows = *reinterpret_cast<TaskbarWindows*>(data);
    if (window_process_id(window) != windows.explorer_pid || taskbar_role(window).empty())
        return TRUE;
    try
    {
        windows.handles.push_back(window);
        return TRUE;
    }
    catch (...)
    {
        return FALSE;
    }
}

json inspect_taskbar(HWND window, DWORD explorer_pid, const std::vector<Monitor>& monitors)
{
    const auto role = taskbar_role(window);
    RECT rect{};
    if (role.empty() || window_process_id(window) != explorer_pid || !GetWindowRect(window, &rect))
        return nullptr;

    const auto handle = MonitorFromWindow(window, MONITOR_DEFAULTTONULL);
    const auto monitor = std::ranges::find(monitors, handle, &Monitor::handle);
    const UINT dpi = GetDpiForWindow(window);
    if (dpi == 0 || window_process_id(window) != explorer_pid || taskbar_role(window) != role)
        return nullptr;

    return {
        {"hwnd", reinterpret_cast<std::uintptr_t>(window)},
        {"role", role},
        {"bounds", bounds(rect)},
        {"dpi", dpi},
        {"monitor", monitor == monitors.end() ? json(nullptr) : json(utf8(monitor->info.szDevice))},
    };
}

void append_taskbars(json& snapshot, const std::vector<Monitor>& monitors)
{
    const DWORD pid = window_process_id(GetShellWindow());
    if (pid == 0)
    {
        snapshot["shellStatus"] = "unavailable";
        return;
    }

    const auto explorer = read_explorer_generation(pid);
    if (!explorer)
    {
        snapshot["shellStatus"] = "unverified";
        return;
    }

    TaskbarWindows windows{pid, {}};
    if (!EnumWindows(collect_taskbar, reinterpret_cast<LPARAM>(&windows)))
    {
        snapshot["shellStatus"] = "enumerationFailed";
        return;
    }

    std::ranges::sort(windows.handles, {}, [](HWND window) {
        return reinterpret_cast<std::uintptr_t>(window);
    });
    auto taskbars = json::array();
    for (const HWND window : windows.handles)
    {
        auto taskbar = inspect_taskbar(window, pid, monitors);
        if (!taskbar.is_null())
            taskbars.push_back(std::move(taskbar));
    }

    if (current_explorer_generation() != explorer)
    {
        snapshot["shellStatus"] = "changedDuringScan";
        return;
    }

    snapshot["explorer"] = {{"pid", explorer->pid}, {"sessionId", explorer->session_id},
        {"creationFileTime", std::to_string(explorer->creation_file_time)}};
    snapshot["shellStatus"] = taskbars.empty() ? "noTaskbars" : "ready";
    snapshot["taskbars"] = std::move(taskbars);
}
}

std::optional<ExplorerGeneration> current_explorer_generation()
{
    const DWORD pid = window_process_id(GetShellWindow());
    if (pid == 0)
        return std::nullopt;
    const auto explorer = read_explorer_generation(pid);
    return window_process_id(GetShellWindow()) == pid ? explorer : std::nullopt;
}

std::vector<DisplayTargets> shell::match_display_targets(std::span<const Monitor> monitors,
    std::span<const DisplayPath> paths)
{
    std::vector<DisplayTargets> matched(monitors.size());
    bool all_paths_matched = true;
    for (const auto& path : paths)
    {
        auto monitor = std::ranges::find_if(monitors, [&](const Monitor& candidate) {
            return equal_windows_name(candidate.info.szDevice, path.source.c_str());
        });
        if (monitor == monitors.end() && path.source_position)
        {
            const auto same_origin = [&](const Monitor& candidate) {
                const auto& rect = candidate.info.rcMonitor;
                return rect.left == path.source_position->x && rect.top == path.source_position->y;
            };
            // Virtual clone sources can have distinct names but share one desktop origin.
            const auto first = std::ranges::find_if(monitors, same_origin);
            if (first != monitors.end() && std::find_if(std::next(first), monitors.end(), same_origin) == monitors.end())
                monitor = first;
        }
        if (monitor == monitors.end())
        {
            all_paths_matched = false;
            continue;
        }

        auto& targets = matched[static_cast<std::size_t>(monitor - monitors.begin())];
        if (path.target.empty())
            targets.complete = false;
        else
            targets.paths.push_back(path.target);
    }

    for (auto& targets : matched)
    {
        std::ranges::sort(targets.paths);
        targets.paths.erase(std::unique(targets.paths.begin(), targets.paths.end()), targets.paths.end());
        targets.complete = targets.complete && all_paths_matched && !targets.paths.empty();
    }
    return matched;
}

std::string_view taskbar_role(HWND window)
{
    wchar_t name[64]{};
    if (GetClassNameW(window, name, static_cast<int>(std::size(name))) == 0)
        return {};
    if (std::wcscmp(name, L"Shell_TrayWnd") == 0)
        return "primary";
    if (std::wcscmp(name, L"Shell_SecondaryTrayWnd") == 0)
        return "secondary";
    return {};
}

TaskbarXamlHosts count_taskbar_xaml_hosts(HWND panel, DWORD expected_owner)
{
    if (!panel || expected_owner == 0 || window_process_id(panel) != expected_owner)
        return {};
    HostEnumeration report{panel, expected_owner};
    EnumChildWindows(panel, count_xaml_host, reinterpret_cast<LPARAM>(&report));
    return report.counts;
}

json discover_taskbars()
{
    std::vector<DisplayPath> paths;
    const LONG path_status = read_display_paths(paths);
    std::vector<Monitor> monitors;
    const bool enumerated = EnumDisplayMonitors(nullptr, nullptr, collect_monitor,
        reinterpret_cast<LPARAM>(&monitors)) != FALSE;
    if (!enumerated)
        monitors.clear();

    json snapshot = {
        {"displayConfigError", path_status},
        {"displayConfigPathCount", paths.size()},
        {"monitorsEnumerated", enumerated},
        {"monitors", json::array()},
        {"explorer", nullptr},
        {"taskbars", json::array()},
    };
    std::ranges::sort(monitors, {}, [](const Monitor& monitor) {
        return std::wstring_view(monitor.info.szDevice);
    });
    auto targets = shell::match_display_targets(monitors, paths);
    for (std::size_t index = 0; index < monitors.size(); ++index)
        snapshot["monitors"].push_back(monitor_details(monitors[index], std::move(targets[index])));

    append_taskbars(snapshot, monitors);
    return snapshot;
}
}
