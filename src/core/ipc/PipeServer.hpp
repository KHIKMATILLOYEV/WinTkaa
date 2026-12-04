// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <string_view>

namespace wintkaa
{
enum class CoreMode;
int run_core_pipe(std::string_view session_id, CoreMode mode);
}
