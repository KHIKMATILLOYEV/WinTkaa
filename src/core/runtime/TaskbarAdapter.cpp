// SPDX-License-Identifier: GPL-3.0-only
#include "TaskbarAdapter.hpp"

namespace wintkaa
{
std::vector<MonitorSnapshot> MockTaskbarAdapter::list_monitors() const
{
    return {
        {"mock-primary", "Демонстрационный основной", true, 1920, 1080},
        {"mock-secondary", "Демонстрационный второй", false, 2560, 1440}
    };
}
}
