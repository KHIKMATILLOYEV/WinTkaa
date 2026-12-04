// SPDX-License-Identifier: GPL-3.0-only
#include "shell/TaskbarInspection.hpp"
#include "shell/ExplorerRuntime.hpp"
#include "shell/ShellDiscovery.hpp"

#include <objbase.h>
#include <oleauto.h>
#include <UIAutomation.h>
#include <wrl/client.h>
#include <algorithm>
#include <cstdint>
#include <iostream>
#include <memory>
#include <nlohmann/json.hpp>

namespace wintkaa
{
namespace
{
using Microsoft::WRL::ComPtr;
using nlohmann::json;
constexpr int child_limit = 32;
constexpr DWORD request_timeout_ms = 1200;

std::string utf8(const wchar_t* text, int length)
{
    if (!text || length <= 0 || length > 256)
        return {};
    const int size = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text, length,
        nullptr, 0, nullptr, nullptr);
    if (size == 0)
        return {};
    std::string value(static_cast<std::size_t>(size), '\0');
    return WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, text, length,
        value.data(), size, nullptr, nullptr) == size ? value : std::string{};
}

void add_build(json& report)
{
    constexpr auto key = L"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion";
    wchar_t build[32]{};
    DWORD size = sizeof(build);
    if (RegGetValueW(HKEY_LOCAL_MACHINE, key, L"CurrentBuildNumber", RRF_RT_REG_SZ,
        nullptr, build, &size) == ERROR_SUCCESS && size >= sizeof(wchar_t))
        report["windowsBuild"] = utf8(build, static_cast<int>(size / sizeof(wchar_t) - 1));

    DWORD revision = 0;
    size = sizeof(revision);
    if (RegGetValueW(HKEY_LOCAL_MACHINE, key, L"UBR", RRF_RT_REG_DWORD,
        nullptr, &revision, &size) == ERROR_SUCCESS)
        report["windowsUbr"] = revision;
}

bool still_taskbar(HWND window, DWORD explorer, const std::string& expected_role)
{
    DWORD owner = 0;
    return GetWindowThreadProcessId(window, &owner) != 0 && owner == explorer &&
        taskbar_role(window) == expected_role;
}

void inspect_xaml_hosts(json& panel, HWND window, DWORD explorer)
{
    const auto role = panel.at("role").get<std::string>();
    if (!still_taskbar(window, explorer, role))
    {
        panel["win32XamlHosts"] = {{"status", "windowChanged"}};
        return;
    }
    const auto report = count_taskbar_xaml_hosts(window, explorer);
    if (!still_taskbar(window, explorer, role))
    {
        panel["win32XamlHosts"] = {{"status", "windowChanged"}};
        return;
    }
    panel["win32XamlHosts"] = {{"status", report.partial ? "partial" : "inspected"},
        {"desktopWindowContentBridge", report.content_bridge},
        {"desktopChildSiteBridge", report.child_site_bridge}};
}

HRESULT prepare_cache(IUIAutomation2& automation, ComPtr<IUIAutomationCacheRequest>& cache)
{
    HRESULT result = automation.put_ConnectionTimeout(request_timeout_ms);
    if (SUCCEEDED(result)) result = automation.put_TransactionTimeout(request_timeout_ms);
    if (SUCCEEDED(result)) result = automation.CreateCacheRequest(cache.GetAddressOf());
    if (SUCCEEDED(result)) result = cache->put_AutomationElementMode(AutomationElementMode_None);
    for (const PROPERTYID property : {UIA_AutomationIdPropertyId, UIA_ClassNamePropertyId,
        UIA_ControlTypePropertyId})
    {
        if (FAILED(result)) break;
        result = cache->AddProperty(property);
    }
    return result;
}

json describe_child(IUIAutomationElement& node, bool& incomplete)
{
    CONTROLTYPEID control_type = 0;
    BSTR id = nullptr;
    BSTR type = nullptr;
    const HRESULT control_status = node.get_CachedControlType(&control_type);
    const HRESULT id_status = node.get_CachedAutomationId(&id);
    const HRESULT type_status = node.get_CachedClassName(&type);
    incomplete = incomplete || FAILED(control_status) || FAILED(id_status) || FAILED(type_status);
    const std::unique_ptr<wchar_t, decltype(&SysFreeString)> id_owner(id, SysFreeString);
    const std::unique_ptr<wchar_t, decltype(&SysFreeString)> type_owner(type, SysFreeString);
    return {{"controlType", control_type},
        {"automationId", utf8(id_owner.get(), static_cast<int>(SysStringLen(id_owner.get())))},
        {"className", utf8(type_owner.get(), static_cast<int>(SysStringLen(type_owner.get())))}};
}

void inspect_panel(json& panel, HWND window, DWORD explorer, IUIAutomation2& automation,
    IUIAutomationCondition& filter, IUIAutomationCacheRequest& cache)
{
    const auto role = panel.at("role").get<std::string>();
    if (!still_taskbar(window, explorer, role))
    {
        panel["accessibilityStatus"] = "windowChanged";
        return;
    }

    ComPtr<IUIAutomationElement> root;
    ComPtr<IUIAutomationElementArray> children;
    int count = 0;
    HRESULT result = automation.ElementFromHandle(window, root.GetAddressOf());
    if (SUCCEEDED(result)) result = root->FindAllBuildCache(TreeScope_Children, &filter, &cache,
        children.GetAddressOf());
    if (SUCCEEDED(result)) result = children->get_Length(&count);
    if (FAILED(result))
    {
        panel["accessibilityStatus"] = "unavailable";
        panel["hresult"] = static_cast<std::uint32_t>(result);
        return;
    }

    auto nodes = json::array();
    bool incomplete = count > child_limit;
    for (int index = 0; index < std::min(count, child_limit); ++index)
    {
        ComPtr<IUIAutomationElement> node;
        if (SUCCEEDED(children->GetElement(index, node.GetAddressOf())))
            nodes.push_back(describe_child(*node.Get(), incomplete));
        else
            incomplete = true;
    }
    if (!still_taskbar(window, explorer, role))
    {
        panel["accessibilityStatus"] = "windowChanged";
        return;
    }
    panel["accessibilityStatus"] = incomplete ? "partial" : "available";
    panel["accessibilityChildren"] = std::move(nodes);
}

void inspect_accessibility(json& report, DWORD explorer)
{
    ComPtr<IUIAutomation2> automation;
    ComPtr<IUIAutomationCacheRequest> cache;
    ComPtr<IUIAutomationCondition> filter;
    HRESULT result = CoCreateInstance(__uuidof(CUIAutomation8), nullptr, CLSCTX_INPROC_SERVER,
        IID_PPV_ARGS(automation.GetAddressOf()));
    if (SUCCEEDED(result)) result = prepare_cache(*automation.Get(), cache);
    if (SUCCEEDED(result)) result = automation->CreateTrueCondition(filter.GetAddressOf());
    if (FAILED(result))
    {
        report["accessibilityStatus"] = "unavailable";
        report["hresult"] = static_cast<std::uint32_t>(result);
        return;
    }
    report["accessibilityStatus"] = "inspected";
    for (auto& panel : report.at("taskbars"))
    {
        const auto handle = reinterpret_cast<HWND>(panel.at("hwnd").get<std::uintptr_t>());
        inspect_panel(panel, handle, explorer, *automation.Get(), *filter.Get(), *cache.Get());
    }
}

void inspect_panels(json& report)
{
    if (report.at("taskbars").empty())
        return;

    const auto invalidate_inspection = [&report] {
        report["accessibilityStatus"] = "unavailable";
        report["accessibilityReason"] = "explorerChanged";
        report.erase("hresult");
        report["explorerRuntime"] = {{"status", "shellChanged"}, {"modules", json::array()}};
        for (auto& panel : report.at("taskbars"))
        {
            panel["accessibilityStatus"] = "windowChanged";
            panel["win32XamlHosts"] = {{"status", "windowChanged"}};
            panel.erase("accessibilityChildren");
            panel.erase("hresult");
        }
    };
    const auto generation = current_explorer_generation();
    const auto& identity = report.at("explorer");
    if (!generation || identity.at("pid") != generation->pid ||
        identity.at("sessionId") != generation->session_id ||
        identity.at("creationFileTime") != std::to_string(generation->creation_file_time))
    {
        invalidate_inspection();
        return;
    }
    for (auto& panel : report.at("taskbars"))
    {
        const auto handle = reinterpret_cast<HWND>(panel.at("hwnd").get<std::uintptr_t>());
        inspect_xaml_hosts(panel, handle, generation->pid);
    }
    const HRESULT initialized = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    if (SUCCEEDED(initialized))
    {
        struct Apartment { ~Apartment() { CoUninitialize(); } } apartment;
        inspect_accessibility(report, generation->pid);
    }
    else
    {
        report["accessibilityStatus"] = "unavailable";
        report["hresult"] = static_cast<std::uint32_t>(initialized);
    }
    if (current_explorer_generation() != generation)
        invalidate_inspection();
}
}

int run_taskbar_inspection()
{
    if (!SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
    {
        std::cerr << "Cannot enable per-monitor DPI awareness (Win32 " << GetLastError() << ").\n";
        return 1;
    }
    auto report = discover_taskbars();
    report["inspection"] = "uiAutomation";
    report["writeAllowed"] = false;
    report["xamlVisualTreeStatus"] = "notInspected";
    report["explorerRuntime"] = probe_explorer_runtime(report.at("explorer"));
    report["accessibilityStatus"] = "noTaskbars";
    add_build(report);
    inspect_panels(report);
    std::cout << report.dump() << '\n';
    return std::cout ? 0 : 1;
}
}
