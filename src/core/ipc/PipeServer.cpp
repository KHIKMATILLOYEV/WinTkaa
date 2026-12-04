// SPDX-License-Identifier: GPL-3.0-only
#include "PipeServer.hpp"

#include "Protocol.hpp"
#include "../runtime/TaskbarAdapter.hpp"
#include "../shell/WindowsTaskbarAdapter.hpp"
#include <windows.h>
#include <array>
#include <cstddef>
#include <iostream>
#include <memory>
#include <span>
#include <vector>

namespace wintkaa
{
namespace
{
constexpr DWORD setup_timeout = 8000;
constexpr DWORD frame_timeout = 5000;

struct CloseHandleDeleter
{
    void operator()(HANDLE handle) const noexcept { CloseHandle(handle); }
};
using Handle = std::unique_ptr<void, CloseHandleDeleter>;

std::vector<std::byte> token_info(HANDLE token, TOKEN_INFORMATION_CLASS type)
{
    DWORD size{};
    GetTokenInformation(token, type, nullptr, 0, &size);
    if (GetLastError() != ERROR_INSUFFICIENT_BUFFER || size == 0)
        return {};
    std::vector<std::byte> buffer(size);
    if (!GetTokenInformation(token, type, buffer.data(), size, &size))
        return {};
    return buffer;
}

Handle create_pipe(std::string_view session_id)
{
    HANDLE raw_token{};
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &raw_token))
        return {};
    const Handle token(raw_token);
    auto groups = token_info(token.get(), TokenLogonSid);
    // Match the Windows token-owner check used by .NET PipeOptions.CurrentUserOnly.
    auto owner_info = token_info(token.get(), TokenOwner);
    if (groups.empty() || owner_info.empty())
        return {};

    auto* session = reinterpret_cast<TOKEN_GROUPS*>(groups.data());
    auto* owner = reinterpret_cast<TOKEN_OWNER*>(owner_info.data());
    if (session->GroupCount != 1 || !IsValidSid(session->Groups[0].Sid) || !IsValidSid(owner->Owner))
        return {};

    alignas(DWORD) std::array<BYTE, sizeof(ACL) + sizeof(ACCESS_ALLOWED_ACE) + SECURITY_MAX_SID_SIZE> acl{};
    auto* dacl = reinterpret_cast<PACL>(acl.data());
    SECURITY_DESCRIPTOR descriptor{};
    if (!InitializeAcl(dacl, static_cast<DWORD>(acl.size()), ACL_REVISION) ||
        !AddAccessAllowedAce(dacl, ACL_REVISION, FILE_GENERIC_READ | FILE_GENERIC_WRITE,
            session->Groups[0].Sid) ||
        !InitializeSecurityDescriptor(&descriptor, SECURITY_DESCRIPTOR_REVISION) ||
        !SetSecurityDescriptorOwner(&descriptor, owner->Owner, FALSE) ||
        !SetSecurityDescriptorDacl(&descriptor, TRUE, dacl, FALSE))
        return {};

    SECURITY_ATTRIBUTES security{static_cast<DWORD>(sizeof(SECURITY_ATTRIBUTES)), &descriptor, FALSE};
    const std::wstring name = L"\\\\.\\pipe\\WinTkaa.M03." +
        std::wstring(session_id.begin(), session_id.end());
    const HANDLE raw = CreateNamedPipeW(name.c_str(),
        PIPE_ACCESS_DUPLEX | FILE_FLAG_OVERLAPPED | FILE_FLAG_FIRST_PIPE_INSTANCE,
        PIPE_TYPE_BYTE | PIPE_READMODE_BYTE | PIPE_WAIT | PIPE_REJECT_REMOTE_CLIENTS,
        1, max_frame_bytes, max_frame_bytes, 0, &security);
    return raw == INVALID_HANDLE_VALUE ? Handle{} : Handle(raw);
}

bool await_pending(HANDLE pipe, OVERLAPPED& overlapped, DWORD& transferred, DWORD timeout)
{
    if (GetOverlappedResultEx(pipe, &overlapped, &transferred, timeout, FALSE))
        return true;
    // Drain completion after cancellation so the OS cannot outlive the buffer or OVERLAPPED.
    CancelIoEx(pipe, &overlapped);
    GetOverlappedResult(pipe, &overlapped, &transferred, TRUE);
    return false;
}

bool connect(HANDLE pipe)
{
    const Handle event(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!event)
        return false;

    OVERLAPPED io{};
    io.hEvent = event.get();
    if (ConnectNamedPipe(pipe, &io))
        return true;
    const DWORD error = GetLastError();
    DWORD transferred{};
    return error == ERROR_PIPE_CONNECTED ||
        (error == ERROR_IO_PENDING && await_pending(pipe, io, transferred, setup_timeout));
}

bool transfer(HANDLE pipe, std::span<std::byte> buffer, bool write, ULONGLONG deadline)
{
    const Handle event(CreateEventW(nullptr, TRUE, FALSE, nullptr));
    if (!event)
        return false;

    while (!buffer.empty())
    {
        const auto now = GetTickCount64();
        if (deadline != 0 && now >= deadline)
            return false;
        const DWORD wait = deadline == 0 ? INFINITE : static_cast<DWORD>(deadline - now);
        OVERLAPPED io{};
        io.hEvent = event.get();
        ResetEvent(io.hEvent);
        DWORD received{};
        const DWORD count = static_cast<DWORD>(buffer.size());
        const BOOL complete = write
            ? WriteFile(pipe, buffer.data(), count, &received, &io)
            : ReadFile(pipe, buffer.data(), count, &received, &io);
        if (!complete && (GetLastError() != ERROR_IO_PENDING || !await_pending(pipe, io, received, wait)))
            return false;
        if (received == 0 || received > count)
            return false;
        buffer = buffer.subspan(received);
    }
    return true;
}

void serve(HANDLE pipe, Protocol& protocol)
{
    while (true)
    {
        FrameHeader header{};
        auto prefix = std::as_writable_bytes(std::span(header));
        // An idle peer can remain connected. Once a frame starts, its remainder is bounded in time.
        if (!transfer(pipe, prefix.first(1), false, 0))
            return;
        const auto deadline = GetTickCount64() + frame_timeout;
        if (!transfer(pipe, prefix.subspan(1), false, deadline))
        {
            protocol.event("frame_incomplete");
            return;
        }
        const auto size = decode_frame_size(header);
        if (size == 0 || size > max_frame_bytes)
        {
            protocol.event("frame_size_rejected");
            return;
        }
        std::string request(size, '\0');
        if (!transfer(pipe, std::as_writable_bytes(std::span(request)), false, deadline))
        {
            protocol.event("frame_incomplete");
            return;
        }
        auto reply = protocol.dispatch(request);
        if (reply.size() > max_frame_bytes)
        {
            protocol.event("reply_size_rejected");
            return;
        }
        header = encode_frame_size(static_cast<std::uint32_t>(reply.size()));
        const auto reply_deadline = GetTickCount64() + frame_timeout;
        if (!transfer(pipe, prefix, true, reply_deadline) ||
            !transfer(pipe, std::as_writable_bytes(std::span(reply)), true, reply_deadline))
            return;
    }
}
}

int run_core_pipe(std::string_view session_id, CoreMode mode)
{
    if (!is_valid_id(session_id))
        return 2;

    const MockTaskbarAdapter mock;
    const WindowsTaskbarAdapter desktop;
    const ITaskbarAdapter& adapter = mode == CoreMode::desktop
        ? static_cast<const ITaskbarAdapter&>(desktop) : static_cast<const ITaskbarAdapter&>(mock);
    Protocol protocol(adapter, std::cerr, mode);
    const auto pipe = create_pipe(session_id);
    if (!pipe || !connect(pipe.get()))
    {
        protocol.event(pipe ? "pipe_connection_failed" : "pipe_setup_failed");
        protocol.stop();
        return 1;
    }
    protocol.client_connected();
    serve(pipe.get(), protocol);
    protocol.stop();
    return 0;
}
}
