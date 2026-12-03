// SPDX-License-Identifier: GPL-3.0-only
#include "shell/ShellDiscovery.hpp"

#include <atomic>
#include <dbt.h>
#include <wtsapi32.h>
#include <cstdint>
#include <iostream>
#include <set>
#include <nlohmann/json.hpp>

namespace wintkaa
{
namespace
{
constexpr wchar_t receiver_class[] = L"WinTkaa.ShellDiscovery";
constexpr UINT_PTR change_timer = 1;
constexpr UINT_PTR settled_timer = 2;
std::atomic<DWORD> watcher_thread{0};

BOOL WINAPI stop_on_console_signal(DWORD signal)
{
    if (signal != CTRL_C_EVENT && signal != CTRL_BREAK_EVENT)
        return FALSE;

    const auto thread = watcher_thread.load();
    return thread != 0 && PostThreadMessageW(thread, WM_QUIT, 0, 0);
}

class Watcher;
thread_local Watcher* receiver = nullptr;

class Watcher
{
public:
    ~Watcher()
    {
        if (console_handler_)
        {
            watcher_thread.store(0);
            SetConsoleCtrlHandler(stop_on_console_signal, FALSE);
        }
        if (location_hook_)
            UnhookWinEvent(location_hook_);
        if (lifecycle_hook_)
            UnhookWinEvent(lifecycle_hook_);
        receiver = nullptr;

        if (session_notifications_)
            WTSUnRegisterSessionNotification(window_);
        if (window_)
            DestroyWindow(window_); // Also destroys the window timers.
        if (window_class_)
            UnregisterClassW(receiver_class, instance_);
    }

    bool start()
    {
        taskbar_created_ = RegisterWindowMessageW(L"TaskbarCreated");
        if (taskbar_created_ == 0)
            return false;

        WNDCLASSW type{};
        type.lpfnWndProc = window_message;
        type.hInstance = instance_;
        type.lpszClassName = receiver_class;
        window_class_ = RegisterClassW(&type);
        if (!window_class_)
            return false;

        // Broadcasts require a top-level window. This one remains hidden.
        window_ = CreateWindowExW(0, receiver_class, L"", WS_POPUP,
            0, 0, 0, 0, nullptr, nullptr, instance_, nullptr);
        if (!window_)
            return false;

        receiver = this;
        constexpr DWORD flags = WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS;
        lifecycle_hook_ = SetWinEventHook(EVENT_OBJECT_CREATE, EVENT_OBJECT_HIDE,
            nullptr, shell_event, 0, 0, flags);
        location_hook_ = SetWinEventHook(EVENT_OBJECT_LOCATIONCHANGE, EVENT_OBJECT_LOCATIONCHANGE,
            nullptr, shell_event, 0, 0, flags);
        if (!lifecycle_hook_ || !location_hook_)
            return false;

        session_notifications_ = WTSRegisterSessionNotification(window_, NOTIFY_FOR_THIS_SESSION) != FALSE;
        if (!session_notifications_)
        {
            const auto error = GetLastError();
            std::cerr << "Session notifications unavailable (Win32 " << error << ").\n";
        }

        watcher_thread.store(GetCurrentThreadId());
        console_handler_ = SetConsoleCtrlHandler(stop_on_console_signal, TRUE) != FALSE;
        if (!console_handler_)
            watcher_thread.store(0);
        return true;
    }

    int run()
    {
        if (!refresh())
            return 1;

        MSG message{};
        BOOL result = 0;
        while ((result = GetMessageW(&message, nullptr, 0, 0)) > 0)
        {
            if (message.hwnd == window_ && message.message == WM_TIMER)
            {
                KillTimer(window_, message.wParam);
                if (message.wParam == change_timer)
                    change_pending_ = false;
                if (!refresh())
                    return 1;
            }
            else
            {
                DispatchMessageW(&message);
            }
        }
        return result == -1 ? 1 : 0;
    }

private:
    bool refresh()
    {
        const auto snapshot = discover_taskbars();
        tracked_.clear();
        for (const auto& entry : snapshot.at("taskbars"))
            tracked_.insert(reinterpret_cast<HWND>(entry.at("hwnd").get<std::uintptr_t>()));

        if (snapshot != previous_)
        {
            std::cout << snapshot.dump() << std::endl;
            previous_ = snapshot;
        }
        return static_cast<bool>(std::cout);
    }

    void schedule_refresh(bool allow_settling)
    {
        if (!change_pending_)
            change_pending_ = SetTimer(window_, change_timer, 100, nullptr) != 0;

        // Explorer and DisplayConfig can settle after the first broadcast.
        if (allow_settling)
            SetTimer(window_, settled_timer, 1000, nullptr);
    }

    static void CALLBACK shell_event(HWINEVENTHOOK, DWORD event, HWND window,
        LONG object, LONG child, DWORD, DWORD)
    {
        if (!receiver || !window || object != OBJID_WINDOW || child != 0)
            return;

        // At destroy time the class may be gone. Only track destroys of observed HWNDs.
        const bool relevant = event == EVENT_OBJECT_DESTROY
            ? receiver->tracked_.contains(window)
            : !taskbar_role(window).empty();
        if (relevant)
            receiver->schedule_refresh(event != EVENT_OBJECT_LOCATIONCHANGE);
    }

    static LRESULT CALLBACK window_message(HWND window, UINT message, WPARAM wparam, LPARAM lparam)
    {
        if (receiver)
        {
            if (message == WM_CLOSE)
            {
                PostQuitMessage(0);
                return 0;
            }
            if (message == receiver->taskbar_created_ || message == WM_DISPLAYCHANGE ||
                message == WM_DPICHANGED || message == WM_SETTINGCHANGE ||
                message == WM_WTSSESSION_CHANGE ||
                (message == WM_DEVICECHANGE && wparam == DBT_DEVNODES_CHANGED) ||
                (message == WM_POWERBROADCAST &&
                    (wparam == PBT_APMSUSPEND || wparam == PBT_APMRESUMEAUTOMATIC)))
            {
                receiver->schedule_refresh(true);
            }
        }
        return DefWindowProcW(window, message, wparam, lparam);
    }

    HINSTANCE instance_ = GetModuleHandleW(nullptr);
    ATOM window_class_ = 0;
    UINT taskbar_created_ = 0;
    HWND window_ = nullptr;
    HWINEVENTHOOK lifecycle_hook_ = nullptr;
    HWINEVENTHOOK location_hook_ = nullptr;
    bool session_notifications_ = false;
    bool console_handler_ = false;
    bool change_pending_ = false;
    std::set<HWND> tracked_;
    nlohmann::json previous_;
};
}

int run_shell_discovery(bool watch)
{
    if (!SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2))
    {
        const auto error = GetLastError();
        std::cerr << "Cannot enable per-monitor DPI awareness (Win32 " << error << ").\n";
        return 1;
    }

    if (!watch)
    {
        std::cout << discover_taskbars().dump() << '\n';
        return std::cout ? 0 : 1;
    }

    Watcher watcher;
    if (!watcher.start())
    {
        const auto error = GetLastError();
        std::cerr << "Cannot start taskbar watcher (Win32 " << error << ").\n";
        return 1;
    }
    return watcher.run();
}
}
