// SPDX-License-Identifier: GPL-3.0-only
#include "XamlDiagnosticExports.hpp"

#include <algorithm>
#include <limits>
#include <string_view>

namespace wintkaa
{
namespace
{
using Image = std::span<const std::uint8_t>;
constexpr std::size_t coff_header_size = 24;
constexpr std::size_t section_header_size = 40;
constexpr std::size_t export_directory_size = 40;
constexpr std::uint32_t max_named_exports = 65536;

bool contains(Image bytes, std::size_t offset, std::size_t size)
{
    return offset <= bytes.size() && size <= bytes.size() - offset;
}

std::uint16_t u16(Image bytes, std::size_t offset)
{
    return static_cast<std::uint16_t>(bytes[offset] | (bytes[offset + 1] << 8));
}

std::uint32_t u32(Image bytes, std::size_t offset)
{
    return u16(bytes, offset) | (static_cast<std::uint32_t>(u16(bytes, offset + 2)) << 16);
}

Image raw_data_at_rva(Image image, Image sections, std::uint32_t rva)
{
    for (std::size_t offset = 0; offset < sections.size(); offset += section_header_size)
    {
        const auto virtual_address = u32(sections, offset + 12);
        const auto raw_size = u32(sections, offset + 16);
        const auto raw_offset = u32(sections, offset + 20);
        if (rva < virtual_address || rva - virtual_address >= raw_size)
            continue;
        if (raw_offset == 0 || !contains(image, raw_offset, raw_size))
            return {};
        const auto delta = rva - virtual_address;
        return image.subspan(static_cast<std::size_t>(raw_offset) + delta, raw_size - delta);
    }
    return {};
}

bool has_name(Image data, std::string_view name)
{
    return data.size() > name.size() && data[name.size()] == 0 &&
        std::ranges::equal(data.first(name.size()), name);
}
}

std::optional<XamlDiagnosticExports> read_xaml_diagnostic_exports(Image image)
{
    constexpr std::size_t pe_offset_field = 60;
    constexpr std::size_t export_directory_field = 112; // PE32+ data directories start here.
    if (!contains(image, pe_offset_field, 4) || u16(image, 0) != 0x5A4D)
        return std::nullopt;

    const auto pe = static_cast<std::size_t>(u32(image, pe_offset_field));
    if (pe < pe_offset_field + 4 || !contains(image, pe, coff_header_size) ||
        u32(image, pe) != 0x00004550 || u16(image, pe + 4) != 0x8664)
        return std::nullopt;

    const auto section_count = u16(image, pe + 6);
    const auto optional_size = u16(image, pe + 20);
    const auto optional_offset = pe + coff_header_size;
    if (section_count == 0 || section_count > 96 || optional_size < export_directory_field ||
        !contains(image, optional_offset, optional_size) || u16(image, optional_offset) != 0x20B)
        return std::nullopt;

    const auto section_offset = optional_offset + optional_size;
    const auto section_size = section_count * section_header_size;
    if (!contains(image, section_offset, section_size))
        return std::nullopt;
    const auto sections = image.subspan(section_offset, section_size);
    if (u32(image, optional_offset + 108) == 0)
        return XamlDiagnosticExports{};
    if (optional_size < export_directory_field + 8)
        return std::nullopt;

    const auto export_rva = u32(image, optional_offset + export_directory_field);
    const auto export_size = u32(image, optional_offset + export_directory_field + 4);
    if (export_rva == 0 && export_size == 0)
        return XamlDiagnosticExports{};
    const auto directory = raw_data_at_rva(image, sections, export_rva);
    if (export_rva == 0 || export_size < export_directory_size || directory.size() < export_directory_size)
        return std::nullopt;

    const auto count = u32(directory, 24);
    if (count == 0)
        return XamlDiagnosticExports{};
    const auto names = raw_data_at_rva(image, sections, u32(directory, 32));
    if (count > max_named_exports || names.size() / sizeof(std::uint32_t) < count)
        return std::nullopt;

    XamlDiagnosticExports found;
    for (std::size_t index = 0; index < count; ++index)
    {
        const auto name = raw_data_at_rva(image, sections, u32(names, index * sizeof(std::uint32_t)));
        if (name.empty())
            return std::nullopt;
        found.initialize |= has_name(name, "InitializeXamlDiagnostics");
        found.initialize_ex |= has_name(name, "InitializeXamlDiagnosticsEx");
    }
    return found;
}
}
