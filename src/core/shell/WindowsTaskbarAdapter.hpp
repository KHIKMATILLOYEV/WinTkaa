// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include "../runtime/TaskbarAdapter.hpp"

namespace wintkaa
{
class WindowsTaskbarAdapter final : public ITaskbarAdapter
{
public:
    DesktopSnapshot desktop_snapshot() const override;
};
}
