// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ExplorerRuntime.hpp"
#include "shell/ShellDiscovery.hpp"
#include "shell/XamlDiagnosticExports.hpp"

#include <array>
#include <cstddef>
#include <iterator>
#include <memory>
#include <string>
#include <string_view>
#include <tlhelp32.h>
#include <utility>
#include <vector>
#include <winver.h>
#include <nlohmann/json.hpp>

namespace wintkaa
{
namespace
{
using nlohmann::json;

struct ModuleKind
{
    const wchar_t* basename;
    const char* name;
    const char* role;
};

constexpr std::array known_modules{
    ModuleKind{L"Windows.UI.Xaml.dll", "Windows.UI.Xaml.dll", "xamlRuntime"},
    ModuleKind{L"Microsoft.UI.Xaml.dll", "Microsoft.UI.Xaml.dll", "xamlRuntime"},
    ModuleKind{L"Taskbar.View.dll", "Taskbar.View.dll", "taskbarView"},
    ModuleKind{L"Taskbar.dll", "Taskbar.dll", "taskbarHost"},
};

struct SnapshotCloser
{
    void operator()(HANDLE handle) const { CloseHandle(handle); }
};

struct MappedViewCloser
{
    void operator()(const void* view) const { UnmapViewOfFile(view); }
};

json probe_xaml_exports(const wchar_t* path, bool system_path)
{
    auto names = json::array();
    if (!system_path)
        return {{"status", "outsideWindowsDirectory"}, {"namedExports", std::move(names)}};

    const HANDLE raw_file = CreateFileW(path, GENERIC_READ, FILE_SHARE_READ | FILE_SHARE_DELETE,
        nullptr, OPEN_EXISTING, FILE_ATTRIBUTE_NORMAL, nullptr);
    if (raw_file == INVALID_HANDLE_VALUE)
        return {{"status", "fileUnavailable"}, {"namedExports", std::move(names)}};

    const std::unique_ptr<void, SnapshotCloser> file(raw_file);
    LARGE_INTEGER size{};
    constexpr LONGLONG max_image_size = 128 * 1024 * 1024;
    if (!GetFileSizeEx(file.get(), &size) || size.QuadPart <= 0 || size.QuadPart > max_image_size)
        return {{"status", "fileUnavailable"}, {"namedExports", std::move(names)}};

    const std::unique_ptr<void, SnapshotCloser> mapping(
        CreateFileMappingW(file.get(), nullptr, PAGE_READONLY, 0, 0, nullptr));
    if (!mapping)
        return {{"status", "fileUnavailable"}, {"namedExports", std::move(names)}};
    const std::unique_ptr<const void, MappedViewCloser> view(
        MapViewOfFile(mapping.get(), FILE_MAP_READ, 0, 0, 0));
    if (!view)
        return {{"status", "fileUnavailable"}, {"namedExports", std::move(names)}};

    const auto exports = read_xaml_diagnostic_exports({static_cast<const std::uint8_t*>(view.get()),
        static_cast<std::size_t>(size.QuadPart)});
    if (!exports)
        return {{"status", "invalidImage"}, {"namedExports", std::move(names)}};
    if (exports->initialize)
        names.push_back("InitializeXamlDiagnostics");
    if (exports->initialize_ex)
        names.push_back("InitializeXamlDiagnosticsEx");
    return {{"status", "checked"}, {"namedExports", std::move(names)}};
}

std::wstring windows_prefix()
{
    wchar_t path[MAX_PATH]{};
    const auto length = GetSystemWindowsDirectoryW(path, static_cast<UINT>(std::size(path)));
    if (length == 0 || length >= std::size(path))
        return {};
    return std::wstring(path, length) + L'\\';
}

bool within_windows_directory(std::wstring_view path, std::wstring_view prefix)
{
    if (prefix.empty() || path.size() <= prefix.size())
        return false;
    const int length = static_cast<int>(prefix.size());
    return CompareStringOrdinal(path.data(), length, prefix.data(), length, TRUE) == CSTR_EQUAL;
}

json fixed_file_version(const wchar_t* path)
{
    DWORD ignored = 0;
    const DWORD size = GetFileVersionInfoSizeW(path, &ignored);
    constexpr DWORD max_version_resource = 1024 * 1024;
    if (size == 0 || size > max_version_resource)
        return nullptr;

    std::vector<std::byte> data(size);
    if (!GetFileVersionInfoW(path, 0, size, data.data()))
        return nullptr;

    void* raw_version = nullptr;
    UINT length = 0;
    if (!VerQueryValueW(data.data(), L"\\", &raw_version, &length) ||
        !raw_version || length < sizeof(VS_FIXEDFILEINFO))
        return nullptr;
    const auto& version = *static_cast<const VS_FIXEDFILEINFO*>(raw_version);
    if (version.dwSignature != VS_FFI_SIGNATURE)
        return nullptr;

    return std::to_string(HIWORD(version.dwFileVersionMS)) + '.' +
        std::to_string(LOWORD(version.dwFileVersionMS)) + '.' +
        std::to_string(HIWORD(version.dwFileVersionLS)) + '.' +
        std::to_string(LOWORD(version.dwFileVersionLS));
}

json probe_status(const char* status)
{
    return {{"status", status}, {"modules", json::array()}};
}

json probe_error(DWORD error)
{
    auto result = probe_status("unavailable");
    result["win32Error"] = error;
    return result;
}
}

json probe_explorer_runtime(const json& shell_identity)
{
    if (shell_identity.is_null())
        return probe_status("noExplorer");

    const auto generation = current_explorer_generation();
    if (!generation || shell_identity.at("pid") != generation->pid ||
        shell_identity.at("sessionId") != generation->session_id ||
        shell_identity.at("creationFileTime") != std::to_string(generation->creation_file_time))
        return probe_status("shellChanged");

    HANDLE raw_snapshot = INVALID_HANDLE_VALUE;
    DWORD error = ERROR_SUCCESS;
    for (int attempt = 0; attempt < 3; ++attempt)
    {
        raw_snapshot = CreateToolhelp32Snapshot(TH32CS_SNAPMODULE, generation->pid);
        if (raw_snapshot != INVALID_HANDLE_VALUE)
            break;
        error = GetLastError();
        if (error != ERROR_BAD_LENGTH)
            break;
    }
    if (raw_snapshot == INVALID_HANDLE_VALUE)
        return probe_error(error);

    const std::unique_ptr<void, SnapshotCloser> snapshot(raw_snapshot);
    MODULEENTRY32W module{};
    module.dwSize = sizeof(module);
    if (!Module32FirstW(snapshot.get(), &module))
        return probe_error(GetLastError());

    const auto prefix = windows_prefix();
    auto modules = json::array();
    do
    {
        for (const auto& kind : known_modules)
        {
            if (CompareStringOrdinal(module.szModule, -1, kind.basename, -1, TRUE) != CSTR_EQUAL)
                continue;
            const bool system_path = within_windows_directory(module.szExePath, prefix);
            json entry{{"name", kind.name}, {"role", kind.role},
                {"windowsDirectory", system_path},
                {"fileVersion", system_path ? fixed_file_version(module.szExePath) : json(nullptr)}};
            if (std::string_view(kind.role) == "xamlRuntime")
                entry["xamlDiagnosticsExports"] = probe_xaml_exports(module.szExePath, system_path);
            modules.push_back(std::move(entry));
            break;
        }
    } while (Module32NextW(snapshot.get(), &module));
    error = GetLastError();

    if (current_explorer_generation() != generation)
        return probe_status("shellChanged");
    if (error != ERROR_NO_MORE_FILES)
        return probe_error(error);

    return {{"status", "enumerated"},
        {"explorerFileVersion", prefix.empty() ? json(nullptr) : fixed_file_version((prefix + L"explorer.exe").c_str())},
        {"modules", std::move(modules)}};
}
}
