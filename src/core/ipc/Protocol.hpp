// SPDX-License-Identifier: GPL-3.0-only
#pragma once

#include <array>
#include <cstdint>
#include <iosfwd>
#include <string>
#include <string_view>

namespace wintkaa
{
class ITaskbarAdapter;
inline constexpr int protocol_version = 1;
inline constexpr unsigned int max_frame_bytes = 64 * 1024;
inline constexpr int max_json_depth = 16;
using FrameHeader = std::array<std::uint8_t, 4>;

constexpr FrameHeader encode_frame_size(std::uint32_t size)
{
    return {static_cast<std::uint8_t>(size), static_cast<std::uint8_t>(size >> 8),
        static_cast<std::uint8_t>(size >> 16), static_cast<std::uint8_t>(size >> 24)};
}

constexpr std::uint32_t decode_frame_size(const FrameHeader& header)
{
    return std::uint32_t{header[0]} | (std::uint32_t{header[1]} << 8)
        | (std::uint32_t{header[2]} << 16) | (std::uint32_t{header[3]} << 24);
}

enum class CoreMode { mock, desktop };

bool is_valid_id(std::string_view value);

class Protocol final
{
public:
    Protocol(const ITaskbarAdapter& adapter, std::ostream& log, CoreMode mode = CoreMode::mock);

    void client_connected();
    void stop();
    void event(std::string_view name);
    std::string dispatch(std::string_view message);

private:
    std::string reject(const std::string* id, std::string_view code);

    const ITaskbarAdapter& adapter_;
    std::ostream& log_;
    const CoreMode mode_;
    std::string_view mode_name() const;
    std::string_view phase_{"starting"};
};
}
