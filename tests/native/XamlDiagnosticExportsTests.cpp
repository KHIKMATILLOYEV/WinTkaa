// SPDX-License-Identifier: GPL-3.0-only
#include "shell/XamlDiagnosticExports.hpp"

#include <algorithm>
#include <array>
#include <gtest/gtest.h>
#include <string_view>

namespace
{
using wintkaa::read_xaml_diagnostic_exports;
constexpr std::size_t section_file_offset = 0x200;
constexpr std::uint32_t section_rva = 0x1000;
constexpr std::size_t name_table = section_file_offset + 0x40;
constexpr std::size_t first_name = section_file_offset + 0x80;

struct TestPeImage
{
    std::array<std::uint8_t, 0x400> bytes{};

    TestPeImage(std::string_view first, std::string_view second)
    {
        write(0, 0x5A4D); // DOS magic and PE header offset.
        write(60, 0x80);
        write(0x80, 0x4550); // PE signature and x64 machine.
        write(0x84, 0x8664);
        write(0x86, 1, 2); // Section count and size of optional header.
        write(0x94, 0xF0, 2);
        write(0x98, 0x20B); // PE32+ magic.
        write(0x98 + 108, 16); // Data directory count then export RVA and size.
        write(0x98 + 112, section_rva);
        write(0x98 + 116, 0x180);
        const std::size_t section = 0x98 + 0xF0;
        write(section + 12, section_rva);
        write(section + 16, 0x200);
        write(section + 20, section_file_offset);
        write(section_file_offset + 24, 2); // Named export count and name table RVA.
        write(section_file_offset + 32, section_rva + 0x40);
        write(name_table, section_rva + 0x80);
        write(name_table + 4, section_rva + 0xC0);
        std::ranges::copy(first, bytes.begin() + first_name);
        std::ranges::copy(second, bytes.begin() + section_file_offset + 0xC0);
    }

    void write(std::size_t offset, std::uint32_t value, std::size_t width = 4)
    {
        for (std::size_t index = 0; index < width; ++index)
            bytes[offset + index] = static_cast<std::uint8_t>(value >> (index * 8));
    }
};
}

TEST(XamlDiagnosticExports, ReadsBothExactNames)
{
    const TestPeImage image("InitializeXamlDiagnosticsEx", "InitializeXamlDiagnostics");
    const auto exports = read_xaml_diagnostic_exports(image.bytes);
    ASSERT_TRUE(exports);
    EXPECT_TRUE(exports->initialize_ex);
    EXPECT_TRUE(exports->initialize);
}

TEST(XamlDiagnosticExports, IgnoresPrefixAndCaseMismatches)
{
    const TestPeImage image("InitializeXamlDiagnosticsEx2", "initializexamldiagnostics");
    const auto exports = read_xaml_diagnostic_exports(image.bytes);
    ASSERT_TRUE(exports);
    EXPECT_FALSE(exports->initialize_ex);
    EXPECT_FALSE(exports->initialize);
}

TEST(XamlDiagnosticExports, SupportsImageWithoutNamedExports)
{
    TestPeImage image("InitializeXamlDiagnosticsEx", "");
    image.write(section_file_offset + 24, 0);
    const auto exports = read_xaml_diagnostic_exports(image.bytes);
    ASSERT_TRUE(exports);
    EXPECT_FALSE(exports->initialize_ex);
}

TEST(XamlDiagnosticExports, RejectsTruncatedImages)
{
    const TestPeImage image("InitializeXamlDiagnosticsEx", "");
    for (std::size_t length = 0; length < image.bytes.size(); ++length)
        EXPECT_FALSE(read_xaml_diagnostic_exports(std::span(image.bytes).first(length))) << length;
}

TEST(XamlDiagnosticExports, RejectsInvalidAddressAndUnsupportedArchitecture)
{
    TestPeImage image("InitializeXamlDiagnosticsEx", "");
    image.write(name_table, 0xFFFFFFFF);
    EXPECT_FALSE(read_xaml_diagnostic_exports(image.bytes));
    image.write(name_table, section_rva + 0x80);
    image.write(0x84, 0xAA64);
    EXPECT_FALSE(read_xaml_diagnostic_exports(image.bytes));
}

TEST(XamlDiagnosticExports, RejectsOversizedNameTableAndCutOffName)
{
    TestPeImage image("InitializeXamlDiagnosticsEx", "");
    image.write(section_file_offset + 24, 0xFFFFFFFF);
    EXPECT_FALSE(read_xaml_diagnostic_exports(image.bytes));

    image.write(section_file_offset + 24, 2);
    image.write(name_table, section_rva + 0x1FF);
    image.bytes.back() = 'I';
    const auto exports = read_xaml_diagnostic_exports(image.bytes);
    ASSERT_TRUE(exports);
    EXPECT_FALSE(exports->initialize_ex);
}
