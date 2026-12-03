// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ShellDiscovery.hpp"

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

struct DisplayPath
{
    std::wstring source;
    std::string target;
};

LONG read_display_paths(std::vector<DisplayPath>& paths)
{
    constexpr UINT32 flags = QDC_ONLY_ACTIVE_PATHS;
    std::vector<DISPLAYCONFIG_PATH_INFO> active;
    LONG status = ERROR_INSUFFICIENT_BUFFER;
    // Topology can change between sizing and querying the arrays.
    for (int attempt = 0; attempt < 3 && status == ERROR_INSUFFICIENT_BUFFER; ++attempt)
    {
        UINT32 path_count = 0;
        UINT32 mode_count = 0;
        status = GetDisplayConfigBufferSizes(flags, &path_count, &mode_count);
        if (status != ERROR_SUCCESS)
            break;
        if (path_count == 0 || mode_count == 0)
            return ERROR_SUCCESS;

        active.resize(path_count);
        std::vector<DISPLAYCONFIG_MODE_INFO> modes(mode_count);
        status = QueryDisplayConfig(flags, &path_count, active.data(), &mode_count, modes.data(), nullptr);
        if (status == ERROR_SUCCESS)
            active.resize(path_count);
    }

    if (status != ERROR_SUCCESS)
        return status;

    for (const auto& path : active)
    {
        DISPLAYCONFIG_SOURCE_DEVICE_NAME source{};
        source.header = {DISPLAYCONFIG_DEVICE_INFO_GET_SOURCE_NAME, sizeof(source),
            path.sourceInfo.adapterId, path.sourceInfo.id};
        const LONG source_status = DisplayConfigGetDeviceInfo(&source.header);
        if (source_status != ERROR_SUCCESS)
        {
            status = source_status;
            continue;
        }

        DISPLAYCONFIG_TARGET_DEVICE_NAME target{};
        target.header = {DISPLAYCONFIG_DEVICE_INFO_GET_TARGET_NAME, sizeof(target),
            path.targetInfo.adapterId, path.targetInfo.id};
        std::string device_path;
        if (DisplayConfigGetDeviceInfo(&target.header) == ERROR_SUCCESS)
            device_path = utf8(target.monitorDevicePath);
        paths.push_back({source.viewGdiDeviceName, std::move(device_path)});
    }

    return status;
}

struct Monitor
{
    HMONITOR handle;
    MONITORINFOEXW info;
};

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

json monitor_details(const Monitor& monitor, const std::vector<DisplayPath>& paths)
{
    const auto& info = monitor.info;
    std::vector<std::string> targets;
    bool failed_target = false;
    // Duplicate mode can expose several physical targets for a single GDI source.
    for (const auto& path : paths)
    {
        if (!equal_windows_name(info.szDevice, path.source.c_str()))
            continue;

        if (path.target.empty())
            failed_target = true;
        else
            targets.push_back(path.target);
    }
    std::ranges::sort(targets);
    targets.erase(std::unique(targets.begin(), targets.end()), targets.end());

    return {
        {"gdiDevice", utf8(info.szDevice)},
        {"primary", (info.dwFlags & MONITORINFOF_PRIMARY) != 0},
        {"bounds", bounds(info.rcMonitor)},
        {"displayConfigComplete", !targets.empty() && !failed_target},
        {"targetDevicePaths", std::move(targets)},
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

    DWORD session = 0;
    DWORD current_session = 0;
    const auto process = open_explorer(pid);
    FILETIME created{}, exited{}, kernel{}, user{};
    if (!process || !ProcessIdToSessionId(pid, &session) ||
        !ProcessIdToSessionId(GetCurrentProcessId(), &current_session) || session != current_session ||
        !GetProcessTimes(process.get(), &created, &exited, &kernel, &user))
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

    if (window_process_id(GetShellWindow()) != pid)
    {
        snapshot["shellStatus"] = "changedDuringScan";
        return;
    }

    const auto start_time = (static_cast<std::uint64_t>(created.dwHighDateTime) << 32) |
        created.dwLowDateTime;
    snapshot["explorer"] = {{"pid", pid}, {"sessionId", session},
        {"creationFileTime", std::to_string(start_time)}};
    snapshot["shellStatus"] = taskbars.empty() ? "noTaskbars" : "ready";
    snapshot["taskbars"] = std::move(taskbars);
}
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
        {"monitorsEnumerated", enumerated},
        {"monitors", json::array()},
        {"explorer", nullptr},
        {"taskbars", json::array()},
    };
    std::ranges::sort(monitors, {}, [](const Monitor& monitor) {
        return std::wstring_view(monitor.info.szDevice);
    });
    for (const auto& monitor : monitors)
        snapshot["monitors"].push_back(monitor_details(monitor, paths));

    append_taskbars(snapshot, monitors);
    return snapshot;
}
}
