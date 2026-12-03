// SPDX-License-Identifier: GPL-3.0-only
#include "Protocol.hpp"

#include "../runtime/TaskbarAdapter.hpp"
#include <algorithm>
#include <nlohmann/json.hpp>
#include <ostream>
#include <unordered_set>
#include <utility>

namespace wintkaa
{
namespace
{
using Json = nlohmann::json;

enum class Handler { status, capabilities, monitors, reserved };
struct Operation
{
    std::string_view name;
    Handler handler;
};

constexpr std::array operations{
    Operation{"GetStatus", Handler::status},
    Operation{"GetCapabilities", Handler::capabilities},
    Operation{"ListMonitors", Handler::monitors},
    Operation{"GetSettings", Handler::reserved},
    Operation{"PreviewPlan", Handler::reserved},
    Operation{"ApplyTrial", Handler::reserved},
    Operation{"ConfirmTrial", Handler::reserved},
    Operation{"CancelTrial", Handler::reserved},
    Operation{"ApplySafe", Handler::reserved},
    Operation{"Undo", Handler::reserved},
    Operation{"Redo", Handler::reserved},
    Operation{"Reset", Handler::reserved},
    Operation{"SetRules", Handler::reserved},
    Operation{"ExportDiagnostics", Handler::reserved}
};

struct JsonRejected {};

Json parse_request(std::string_view input)
{
    std::array<std::unordered_set<std::string>, max_json_depth + 1> names;
    const auto check = [&](int depth, Json::parse_event_t event, Json& value) {
        if (depth >= max_json_depth)
            throw JsonRejected{};
        if (event == Json::parse_event_t::object_start)
            names[static_cast<std::size_t>(depth) + 1].clear();
        if (event == Json::parse_event_t::key &&
            !names[static_cast<std::size_t>(depth)].insert(value.get_ref<const std::string&>()).second)
            throw JsonRejected{};
        return true;
    };
    return Json::parse(input, check, false);
}

Json capability_registry()
{
    auto items = Json::array();
    for (const auto& operation : operations)
        items.push_back({{"operation", operation.name},
            {"availability", operation.handler == Handler::reserved ? "unavailable" : "mock"}});
    return {{"capabilities", std::move(items)}};
}

Json monitor_snapshot(const ITaskbarAdapter& adapter)
{
    auto items = Json::array();
    for (const auto& display : adapter.list_monitors())
        items.push_back({{"id", display.id}, {"label", display.label}, {"primary", display.primary},
            {"width", display.width}, {"height", display.height}});
    return {{"monitors", std::move(items)}};
}
}

bool is_valid_id(std::string_view value)
{
    return value.size() == 32 && std::ranges::all_of(value, [](char ch) {
        return (ch >= '0' && ch <= '9') || (ch >= 'a' && ch <= 'f');
    });
}

Protocol::Protocol(const ITaskbarAdapter& adapter, std::ostream& log) : adapter_(adapter), log_(log)
{
    event("runtime_starting");
}

void Protocol::client_connected()
{
    phase_ = "ready";
    event("runtime_ready");
}

void Protocol::stop()
{
    phase_ = "stopped";
    event("runtime_stopped");
}

void Protocol::event(std::string_view name)
{
    log_ << Json{{"level", "info"}, {"component", "core"}, {"mode", "mock"},
        {"event", name}, {"phase", phase_}}.dump() << '\n' << std::flush;
}

std::string Protocol::reject(const std::string* id, std::string_view code)
{
    log_ << Json{{"level", "warning"}, {"component", "core"}, {"mode", "mock"},
        {"event", "request_rejected"}, {"errorCode", code}}.dump() << '\n' << std::flush;
    return Json{{"protocolVersion", protocol_version}, {"requestId", id ? Json(*id) : Json(nullptr)},
        {"result", nullptr}, {"errorCode", code}}.dump();
}

std::string Protocol::dispatch(std::string_view message)
{
    if (message.empty() || message.size() > max_frame_bytes)
        return reject(nullptr, "InvalidRequest");

    Json request;
    try { request = parse_request(message); }
    catch (const JsonRejected&) { return reject(nullptr, "InvalidJson"); }
    if (request.is_discarded())
        return reject(nullptr, "InvalidJson");
    if (!request.is_object() || !request.contains("requestId") || !request["requestId"].is_string())
        return reject(nullptr, "InvalidRequest");

    const auto& id = request["requestId"].get_ref<const std::string&>();
    if (!is_valid_id(id))
        return reject(nullptr, "InvalidRequest");
    if (request.size() != 4 || !request.contains("protocolVersion") || !request.contains("operation") ||
        !request.contains("payload") || !request["protocolVersion"].is_number_integer() ||
        !request["operation"].is_string())
        return reject(&id, "InvalidRequest");
    if (request["protocolVersion"] != protocol_version)
        return reject(&id, "UnsupportedVersion");
    if (!request["payload"].is_object())
        return reject(&id, "InvalidPayload");

    const auto& name = request["operation"].get_ref<const std::string&>();
    const auto op = std::ranges::find(operations, name, &Operation::name);
    if (op == operations.end())
        return reject(&id, "UnknownOperation");
    if (op->handler == Handler::reserved)
        return reject(&id, "UnsupportedOperation");
    if (!request["payload"].empty())
        return reject(&id, "InvalidPayload");

    Json result;
    switch (op->handler)
    {
    case Handler::status: result = {{"mode", "mock"}, {"phase", phase_}}; break;
    case Handler::capabilities: result = capability_registry(); break;
    case Handler::monitors: result = monitor_snapshot(adapter_); break;
    case Handler::reserved: return reject(&id, "UnsupportedOperation");
    }
    return Json{{"protocolVersion", protocol_version}, {"requestId", id},
        {"result", std::move(result)}, {"errorCode", nullptr}}.dump();
}
}
