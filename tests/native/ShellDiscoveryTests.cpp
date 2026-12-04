// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ShellDiscovery.hpp"
#include "shell/DisplayTopology.hpp"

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
    explicit LookalikeWindow(const wchar_t* name, HWND parent = nullptr) : name_(name)
    {
        WNDCLASSW type{};
        type.hInstance = instance_;
        type.lpfnWndProc = DefWindowProcW;
        type.lpszClassName = name_;
        registered_ = RegisterClassW(&type) != 0;
        if (registered_)
            handle = CreateWindowExW(0, name_, L"", parent ? WS_CHILD : WS_POPUP, 0, 0, 40, 30,
                parent, nullptr, instance_, nullptr);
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

TEST(ShellDiscovery, CountsKnownXamlHostsOnlyUnderTheSelectedRoot)
{
    const LookalikeWindow primary(L"WinTkaaPrimaryFixture");
    const LookalikeWindow secondary(L"WinTkaaSecondaryFixture");
    ASSERT_NE(primary.handle, nullptr);
    ASSERT_NE(secondary.handle, nullptr);
    const LookalikeWindow unrelated(L"WinTkaaHostContainer", secondary.handle);
    ASSERT_NE(unrelated.handle, nullptr);
    const LookalikeWindow content_bridge(L"Windows.UI.Composition.DesktopWindowContentBridge", primary.handle);
    const LookalikeWindow child_site(L"Microsoft.UI.Content.DesktopChildSiteBridge", unrelated.handle);
    const LookalikeWindow suffix(L"Microsoft.UI.Content.DesktopChildSiteBridgeFake", primary.handle);
    ASSERT_NE(content_bridge.handle, nullptr);
    ASSERT_NE(child_site.handle, nullptr);
    ASSERT_NE(suffix.handle, nullptr);

    const auto pid = GetCurrentProcessId();
    const auto primary_counts = wintkaa::count_taskbar_xaml_hosts(primary.handle, pid);
    EXPECT_EQ(primary_counts.content_bridge, 1u);
    EXPECT_EQ(primary_counts.child_site_bridge, 0u);
    EXPECT_FALSE(primary_counts.partial);

    const auto secondary_counts = wintkaa::count_taskbar_xaml_hosts(secondary.handle, pid);
    EXPECT_EQ(secondary_counts.content_bridge, 0u);
    EXPECT_EQ(secondary_counts.child_site_bridge, 1u);
    EXPECT_FALSE(secondary_counts.partial);

    const auto wrong_owner = wintkaa::count_taskbar_xaml_hosts(primary.handle, pid + 1);
    EXPECT_EQ(wrong_owner.content_bridge, 0u);
    EXPECT_EQ(wrong_owner.child_site_bridge, 0u);
}

wintkaa::shell::Monitor monitor_at(std::wstring_view name, LONG left)
{
    wintkaa::shell::Monitor monitor{};
    std::ranges::copy(name, monitor.info.szDevice);
    monitor.info.rcMonitor = {left, 0, left + 1920, 1080};
    return monitor;
}

TEST(ShellDiscovery, MatchesVirtualCloneSourcesAtTheSameDesktopOrigin)
{
    const std::vector monitors{monitor_at(L"DISPLAY6", 0), monitor_at(L"DISPLAY2", -1920)};
    const std::vector<wintkaa::shell::DisplayPath> paths{
        {L"DISPLAY8", POINTL{0, 0}, "clone-b"},
        {L"DISPLAY9", POINTL{0, 0}, "clone-a"},
        {L"display6", std::nullopt, "clone-a"},
        {L"DISPLAY2", POINTL{-1920, 0}, "extended"},
    };

    const auto targets = wintkaa::shell::match_display_targets(monitors, paths);
    ASSERT_EQ(targets.size(), 2u);
    EXPECT_TRUE(targets[0].complete);
    EXPECT_EQ(targets[0].paths, (std::vector<std::string>{"clone-a", "clone-b"}));
    EXPECT_TRUE(targets[1].complete);
    EXPECT_EQ(targets[1].paths, std::vector<std::string>{"extended"});
}

TEST(ShellDiscovery, LeavesAnAmbiguousSourcePositionUnassigned)
{
    const std::vector monitors{monitor_at(L"DISPLAY6", 0), monitor_at(L"DISPLAY2", 0)};
    const std::vector<wintkaa::shell::DisplayPath> paths{
        {L"DISPLAY6", POINTL{0, 0}, "known"},
        {L"DISPLAY8", POINTL{0, 0}, "ambiguous"},
    };

    const auto targets = wintkaa::shell::match_display_targets(monitors, paths);
    ASSERT_EQ(targets.size(), 2u);
    EXPECT_FALSE(targets[0].complete);
    EXPECT_EQ(targets[0].paths, std::vector<std::string>{"known"});
    EXPECT_FALSE(targets[1].complete);
    EXPECT_TRUE(targets[1].paths.empty());
}
}
