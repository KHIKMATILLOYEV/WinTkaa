// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ShellDiscovery.hpp"

#include <algorithm>
#include <cstdint>
#include <set>
#include <string>
#include <vector>
#include <gtest/gtest.h>
#include <nlohmann/json.hpp>

namespace
{
class LookalikeWindow
{
public:
    explicit LookalikeWindow(const wchar_t* name) : name_(name)
    {
        WNDCLASSW type{};
        type.hInstance = instance_;
        type.lpfnWndProc = DefWindowProcW;
        type.lpszClassName = name_;
        registered_ = RegisterClassW(&type) != 0;
        if (registered_)
            handle = CreateWindowExW(0, name_, L"", WS_POPUP, 0, 0, 40, 30,
                nullptr, nullptr, instance_, nullptr);
    }

    ~LookalikeWindow()
    {
        if (handle)
            DestroyWindow(handle);
        if (registered_)
            UnregisterClassW(name_, instance_);
    }

    HWND handle = nullptr;

private:
    HINSTANCE instance_ = GetModuleHandleW(nullptr);
    const wchar_t* name_;
    bool registered_ = false;
};

TEST(ShellDiscovery, RejectsLookalikeTaskbarWindowsFromAnotherProcess)
{
    const LookalikeWindow primary(L"Shell_TrayWnd");
    const LookalikeWindow secondary(L"Shell_SecondaryTrayWnd");
    ASSERT_NE(primary.handle, nullptr);
    ASSERT_NE(secondary.handle, nullptr);
    EXPECT_EQ(wintkaa::taskbar_role(primary.handle), "primary");
    EXPECT_EQ(wintkaa::taskbar_role(secondary.handle), "secondary");

    const auto snapshot = wintkaa::discover_taskbars();
    for (const auto& taskbar : snapshot.at("taskbars"))
    {
        const auto window = reinterpret_cast<HWND>(taskbar.at("hwnd").get<std::uintptr_t>());
        EXPECT_NE(window, primary.handle);
        EXPECT_NE(window, secondary.handle);
        EXPECT_NE(snapshot.at("explorer").at("pid").get<DWORD>(), GetCurrentProcessId());
    }
}

TEST(ShellDiscovery, ReturnsOnlySnapshotMonitorReferences)
{
    const auto snapshot = wintkaa::discover_taskbars();
    std::set<std::string> sources;
    for (const auto& monitor : snapshot.at("monitors"))
    {
        EXPECT_TRUE(sources.insert(monitor.at("gdiDevice").get<std::string>()).second);
        const auto paths = monitor.at("targetDevicePaths").get<std::vector<std::string>>();
        EXPECT_TRUE(std::ranges::is_sorted(paths));
        EXPECT_EQ(std::ranges::adjacent_find(paths), paths.end());
        if (monitor.at("displayConfigComplete").get<bool>())
            EXPECT_FALSE(paths.empty());
    }

    const auto& taskbars = snapshot.at("taskbars");
    if (snapshot.at("shellStatus") != "ready")
        EXPECT_TRUE(taskbars.empty());
    for (const auto& taskbar : taskbars)
    {
        EXPECT_GT(taskbar.at("dpi").get<UINT>(), 0u);
        const auto& monitor = taskbar.at("monitor");
        if (!monitor.is_null())
            EXPECT_TRUE(sources.contains(monitor.get<std::string>()));
    }
}
}
