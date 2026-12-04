// SPDX-License-Identifier: GPL-3.0-only
using System.Text.Json;
using System.Text.Json.Serialization;

namespace WinTkaa.Contracts;

public sealed class CoreClient(ICoreTransport transport, TimeSpan timeout)
{
    public const int Version = 1;
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = false,
        MaxDepth = 16,
        NumberHandling = JsonNumberHandling.Strict,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true
    };
    private readonly SemaphoreSlim requests = new(1, 1);

    public Task<CoreStatus> GetStatusAsync(CancellationToken token) =>
        SendAsync<CoreStatus>("GetStatus", token);

    public Task<CapabilitiesResult> GetCapabilitiesAsync(CancellationToken token) =>
        SendAsync<CapabilitiesResult>("GetCapabilities", token);

    public Task<MonitorsResult> ListMonitorsAsync(CancellationToken token) =>
        SendAsync<MonitorsResult>("ListMonitors", token);


    public Task<DesktopSnapshot> GetDesktopSnapshotAsync(CancellationToken token) =>
        SendAsync<DesktopSnapshot>("GetDesktopSnapshot", token);

    private async Task<T> SendAsync<T>(string operation, CancellationToken token) where T : class
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            await requests.WaitAsync(deadline.Token).ConfigureAwait(false);
            try
            {
                string id = Guid.NewGuid().ToString("N");
                byte[] request = JsonSerializer.SerializeToUtf8Bytes(
                    new { protocolVersion = Version, requestId = id, operation, payload = new { } },
                    JsonOptions);
                byte[] reply = await transport.ExchangeAsync(request, deadline.Token).ConfigureAwait(false);
                deadline.Token.ThrowIfCancellationRequested();
                return ReadReply<T>(reply, id);
            }
            finally { requests.Release(); }
        }
        catch (OperationCanceledException e) when (!token.IsCancellationRequested && deadline.IsCancellationRequested)
        {
            throw new CoreProtocolException(CoreError.Timeout, e);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            token.ThrowIfCancellationRequested();
            var code = deadline.IsCancellationRequested ? CoreError.Timeout : CoreError.TransportUnavailable;
            throw new CoreProtocolException(code, e);
        }
    }

    private static T ReadReply<T>(byte[] reply, string requestId) where T : class
    {
        if (reply.Length == 0 || reply.Length > FrameCodec.MaxBodySize)
            throw new CoreProtocolException(CoreError.InvalidResponse);
        try
        {
            // JsonDocument also rejects duplicate keys in .NET 10.
            using var doc = JsonDocument.Parse(reply, new JsonDocumentOptions
            {
                MaxDepth = 16,
                AllowDuplicateProperties = false
            });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object || root.GetPropertyCount() != 4 ||
                !root.TryGetProperty("protocolVersion", out var version) ||
                version.ValueKind != JsonValueKind.Number ||
                !version.TryGetInt32(out int protocolVersion) ||
                !root.TryGetProperty("requestId", out var id) ||
                id.ValueKind != JsonValueKind.String || id.GetString() != requestId ||
                !root.TryGetProperty("errorCode", out var error) || !root.TryGetProperty("result", out var result))
                throw new CoreProtocolException(CoreError.InvalidResponse);

            if (protocolVersion != Version)
                throw new CoreProtocolException(CoreError.UnsupportedVersion);
            if (error.ValueKind == JsonValueKind.Null && result.ValueKind == JsonValueKind.Object)
            {
                T? decoded = result.Deserialize<T>(JsonOptions);
                if (decoded is not null && IsValidResult(decoded))
                    return decoded;
                throw new CoreProtocolException(CoreError.InvalidResponse);
            }

            if (result.ValueKind == JsonValueKind.Null && error.ValueKind == JsonValueKind.String)
            {
                string? name = error.GetString();
                if (Enum.TryParse<CoreError>(name, out var code) && code.ToString() == name &&
                    code is CoreError.InvalidJson or CoreError.InvalidRequest or CoreError.UnsupportedVersion or
                        CoreError.InvalidPayload or CoreError.UnknownOperation or CoreError.UnsupportedOperation)
                    throw new CoreProtocolException(code);
            }
            throw new CoreProtocolException(CoreError.InvalidResponse);
        }
        catch (JsonException e)
        {
            throw new CoreProtocolException(CoreError.InvalidResponse, e);
        }
    }

    private static bool IsValidResult(object result) => result switch
    {
        CoreStatus { Mode: "mock" or "desktop", Phase: "starting" or "ready" or "stopped" } => true,
        CapabilitiesResult registry => registry.Capabilities.All(value =>
            value is { Operation.Length: > 0 and <= 32, Availability: "mock" or "readOnly" or "unavailable" }),
        MonitorsResult snapshot => ValidMonitors(snapshot.Monitors),
        DesktopSnapshot snapshot => ValidMonitors(snapshot.Monitors) && snapshot.Taskbars.All(panel =>
            panel is { Role: "primary" or "secondary", Dpi: > 0 } &&
            snapshot.Monitors.Any(monitor => monitor.Id == panel.MonitorId)),
        _ => false
    };

    private static bool ValidMonitors(CoreMonitor[] monitors) =>
        monitors.All(value => value is
            { Id.Length: > 0 and <= 128, Label.Length: > 0 and <= 128, Width: > 0, Height: > 0 }) &&
        monitors.Select(value => value.Id).Distinct(StringComparer.Ordinal).Count() == monitors.Length;
}
