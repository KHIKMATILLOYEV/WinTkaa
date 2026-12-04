// SPDX-License-Identifier: GPL-3.0-only
#include "TaskbarAdapter.hpp"

namespace wintkaa
{
DesktopSnapshot MockTaskbarAdapter::desktop_snapshot() const
{
    return {{
        {"mock-primary", "Демонстрационный основной", true, 1920, 1080},
        {"mock-secondary", "Демонстрационный второй", false, 2560, 1440}
    }, {}, std::nullopt};
}
}
