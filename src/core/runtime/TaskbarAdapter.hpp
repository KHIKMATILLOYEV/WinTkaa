// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <optional>
#include <string>
#include <vector>

namespace wintkaa
{
struct MonitorSnapshot
{
    std::string id;
    std::string label;
    bool primary;
    int width;
    int height;
};

struct TaskbarSnapshot
{
    std::string monitor_id;
    std::string role;
    unsigned int dpi;
};

struct DesktopSnapshot
{
    std::vector<MonitorSnapshot> monitors;
    std::vector<TaskbarSnapshot> taskbars;
    std::optional<bool> auto_hide;
};

class ITaskbarAdapter
{
public:
    virtual ~ITaskbarAdapter() = default;
    virtual DesktopSnapshot desktop_snapshot() const = 0;
};

class MockTaskbarAdapter final : public ITaskbarAdapter
{
public:
    DesktopSnapshot desktop_snapshot() const override;
};
}
