// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <nlohmann/json_fwd.hpp>

namespace wintkaa
{
nlohmann::json probe_explorer_runtime(const nlohmann::json& shell_identity);
}
