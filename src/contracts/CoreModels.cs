// SPDX-License-Identifier: GPL-3.0-only
namespace WinTkaa.Contracts;

public sealed record CoreStatus(string Mode, string Phase);
public sealed record CoreCapability(string Operation, string Availability);
public sealed record CoreMonitor(string Id, string Label, bool Primary, int Width, int Height);
public sealed record CapabilitiesResult(CoreCapability[] Capabilities);
public sealed record MonitorsResult(CoreMonitor[] Monitors);
public sealed record CoreTaskbar(string MonitorId, string Role, int Dpi);
public sealed record DesktopSnapshot(CoreMonitor[] Monitors, CoreTaskbar[] Taskbars, bool? AutoHide);

public enum CoreError
{
    InvalidJson,
    InvalidRequest,
    UnsupportedVersion,
    InvalidPayload,
    UnknownOperation,
    UnsupportedOperation,
    InvalidResponse,
    TransportUnavailable,
    Timeout
}

public sealed class CoreProtocolException(CoreError code, Exception? inner = null)
    : Exception(code.ToString(), inner)
{
    public CoreError Code { get; } = code;
}

public interface ICoreTransport
{
    Task<byte[]> ExchangeAsync(byte[] request, CancellationToken cancellationToken);
}
