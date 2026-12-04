// SPDX-License-Identifier: GPL-3.0-only
#include "ipc/Protocol.hpp"
#include "runtime/TaskbarAdapter.hpp"
#include <algorithm>
#include <fstream>
#include <gtest/gtest.h>
#include <nlohmann/json.hpp>
#include <sstream>

namespace
{
using Json = nlohmann::json;

struct ProtocolTests : testing::Test
{
    const wintkaa::MockTaskbarAdapter adapter;
    std::ostringstream trace;
    wintkaa::Protocol protocol{adapter, trace};
};

TEST_F(ProtocolTests, SharedFixturesMatchWireResponses)
{
    std::ifstream input("fixtures-v1.json", std::ios::binary);
    ASSERT_TRUE(input);
    const auto fixtures = Json::parse(input);
    ASSERT_FALSE(fixtures.empty());
    protocol.client_connected();
    for (const auto& scenario : fixtures)
    {
        SCOPED_TRACE(scenario.at("name").dump());
        EXPECT_EQ(Json::parse(protocol.dispatch(scenario.at("request").dump())), scenario.at("response"));
    }
}

TEST_F(ProtocolTests, RejectsSyntaxDuplicatesAndExcessiveNesting)
{
    constexpr auto duplicates = R"({"protocolVersion":1,"protocolVersion":2})";
    const std::string nesting(30, '[');
    for (const auto& invalid : {std::string{"{"}, std::string{duplicates}, nesting + "0" + std::string(30, ']')})
    {
        const auto response = Json::parse(protocol.dispatch(invalid));
        EXPECT_EQ(response.at("errorCode"), "InvalidJson");
        EXPECT_TRUE(response.at("requestId").is_null());
    }
}

TEST_F(ProtocolTests, ValidatesEnvelopeAndBoundsBeforeDispatch)
{
    const auto invalid = Json::parse(protocol.dispatch(R"({"requestId":"not-an-id"})"));
    EXPECT_EQ(invalid.at("errorCode"), "InvalidRequest");
    const auto over = Json::parse(protocol.dispatch(std::string(wintkaa::max_frame_bytes + 1, 'x')));
    EXPECT_EQ(over.at("errorCode"), "InvalidRequest");
    EXPECT_TRUE(wintkaa::is_valid_id("0000000000000000000000000000000a"));
    EXPECT_FALSE(wintkaa::is_valid_id("0000000000000000000000000000000A"));
}

TEST_F(ProtocolTests, LifecycleLogsStructuredEventsWithoutPayload)
{
    protocol.client_connected();
    protocol.dispatch(R"({"private":"should not be in the trace"})");
    protocol.stop();

    std::istringstream events(trace.str());
    const std::array expected{"runtime_starting", "runtime_ready", "request_rejected", "runtime_stopped"};
    for (const auto* name : expected)
    {
        std::string line;
        ASSERT_TRUE(std::getline(events, line));
        const auto record = Json::parse(line);
        EXPECT_EQ(record.at("event"), name);
        EXPECT_EQ(record.at("component"), "core");
        EXPECT_EQ(line.find("private"), std::string::npos);
    }
}

class DesktopAdapterFixture final : public wintkaa::ITaskbarAdapter
{
public:
    wintkaa::DesktopSnapshot desktop_snapshot() const override
    {
        return {
            {{"win-display:fixture", "DISPLAY6", true, 1600, 900}},
            {{"win-display:fixture", "primary", 120}},
            false
        };
    }
};

TEST(DesktopProtocol, AdvertisesReadOnlyCapabilitiesAndPairsTaskbarsWithMonitors)
{
    const DesktopAdapterFixture adapter;
    std::ostringstream trace;
    wintkaa::Protocol protocol(adapter, trace, wintkaa::CoreMode::desktop);
    protocol.client_connected();
    const auto dispatch = [&](const char* operation) {
        const auto request = Json{{"protocolVersion", 1}, {"requestId", "00000000000000000000000000000001"},
            {"operation", operation}, {"payload", Json::object()}};
        return Json::parse(protocol.dispatch(request.dump()));
    };
    EXPECT_EQ(dispatch("GetStatus")["result"]["mode"], "desktop");
    const auto desktop = dispatch("GetDesktopSnapshot")["result"];
    EXPECT_EQ(desktop["taskbars"][0]["monitorId"], desktop["monitors"][0]["id"]);
    EXPECT_EQ(desktop["taskbars"][0]["dpi"], 120);
    EXPECT_EQ(desktop["autoHide"], false);
    const auto capabilities = dispatch("GetCapabilities")["result"]["capabilities"];
    const auto availability = [&](std::string_view operation) {
        const auto entry = std::ranges::find_if(capabilities, [&](const Json& item) {
            const auto& name = item.at("operation").get_ref<const std::string&>();
            return std::string_view(name) == operation;
        });
        return entry == capabilities.end() ? Json(nullptr) : (*entry)["availability"];
    };
    EXPECT_EQ(availability("GetDesktopSnapshot"), "readOnly");
    EXPECT_EQ(availability("ApplyTrial"), "unavailable");
    EXPECT_EQ(dispatch("ApplyTrial")["errorCode"], "UnsupportedOperation");
}

TEST(Framing, EncodesUnsignedLittleEndianBoundary)
{
    EXPECT_EQ(wintkaa::encode_frame_size(65536), (wintkaa::FrameHeader{0, 0, 1, 0}));
    EXPECT_EQ(wintkaa::decode_frame_size(wintkaa::FrameHeader{1, 0, 1, 0}), 65537u);
}
}
