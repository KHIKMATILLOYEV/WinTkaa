// SPDX-License-Identifier: GPL-3.0-only
#pragma once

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

class ITaskbarAdapter
{
public:
    virtual ~ITaskbarAdapter() = default;
    virtual std::vector<MonitorSnapshot> list_monitors() const = 0;
};

class MockTaskbarAdapter final : public ITaskbarAdapter
{
public:
    std::vector<MonitorSnapshot> list_monitors() const override;
};
}
