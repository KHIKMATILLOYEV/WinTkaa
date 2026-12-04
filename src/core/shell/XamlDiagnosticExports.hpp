// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <cstdint>
#include <optional>
#include <span>

namespace wintkaa
{
struct XamlDiagnosticExports
{
    bool initialize = false;
    bool initialize_ex = false;
};

// Recognizes named exports in an on-disk x64 PE image.
std::optional<XamlDiagnosticExports> read_xaml_diagnostic_exports(std::span<const std::uint8_t> image);
}
