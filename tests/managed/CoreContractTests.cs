// SPDX-License-Identifier: GPL-3.0-only
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using WinTkaa.Contracts;
using Xunit;

namespace WinTkaa.ContractTests;

public sealed class CoreContractTests
{
    private static CancellationToken TestToken => TestContext.Current.CancellationToken;

    [Fact]
    public async Task SharedFixturesDeserializeForEachReadOperation()
    {
        using var fixture = JsonDocument.Parse(File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "fixtures-v1.json")));
        var client = new CoreClient(new StubTransport((bytes, _) =>
        {
            using var message = JsonDocument.Parse(bytes);
            JsonElement request = message.RootElement;
            string? operation = request.GetProperty("operation").GetString();
            var match = fixture.RootElement.EnumerateArray().First(entry =>
                entry.GetProperty("request").GetProperty("operation").GetString() == operation);
            Assert.Equal(1, request.GetProperty("protocolVersion").GetInt32());
            Assert.Equal(0, request.GetProperty("payload").GetPropertyCount());
            Assert.Matches("^[0-9a-f]{32}$", request.GetProperty("requestId").GetString()!);
            var reply = JsonNode.Parse(match.GetProperty("response").GetRawText())!;
            reply["requestId"] = request.GetProperty("requestId").GetString();
            return Task.FromResult(JsonSerializer.SerializeToUtf8Bytes(reply));
        }), TimeSpan.FromSeconds(2));

        Assert.Equal(new CoreStatus("mock", "ready"), await client.GetStatusAsync(TestToken));
        var capabilities = (await client.GetCapabilitiesAsync(TestToken)).Capabilities;
        Assert.Equal(3, capabilities.Count(c => c.Availability == "mock"));
        Assert.Contains(capabilities, c => c is { Operation: "ApplyTrial", Availability: "unavailable" });
        var monitors = (await client.ListMonitorsAsync(TestToken)).Monitors;
        Assert.Equal(2, monitors.Length);
        Assert.Single(monitors, m => m.Primary);
    }

    [Fact]
    public async Task ReadsDesktopStateAndKeepsAnUnknownAutoHideValue()
    {
        Assert.Equal(new CoreStatus("desktop", "ready"),
            await ReplyWith(1, """{"mode":"desktop","phase":"ready"}""").GetStatusAsync(TestToken));
        var client = ReplyWith(1, """
            {"monitors":[{"id":"live-a","label":"DISPLAY1","primary":true,"width":1920,"height":1080}],
             "taskbars":[{"monitorId":"live-a","role":"primary","dpi":120}],"autoHide":null}
            """);
        var snapshot = await client.GetDesktopSnapshotAsync(TestToken);
        Assert.Equal(new CoreTaskbar("live-a", "primary", 120), Assert.Single(snapshot.Taskbars));
        Assert.Null(snapshot.AutoHide);
    }

    [Theory]
    [InlineData("""{"monitors":[],"taskbars":[{"monitorId":"absent","role":"primary","dpi":96}],"autoHide":false}""")]
    [InlineData("""{"monitors":[],"taskbars":[]}""")]
    public async Task RejectsAnIncompleteDesktopSnapshot(string payload) =>
        await Error(ReplyWith(1, payload).GetDesktopSnapshotAsync(TestToken), CoreError.InvalidResponse);

    [Fact]
    public async Task RejectsResponseVersionMismatch()
    {
        var client = ReplyWith(2, """{"mode":"mock","phase":"ready"}""");
        await Error(client.GetStatusAsync(TestToken), CoreError.UnsupportedVersion);
    }

    [Theory]
    [InlineData("""{"mode":"mock"}""")]
    [InlineData("""{"mode":"mock","phase":"ready","extra":true}""")]
    [InlineData("""{"mode":"mock","mode":"mock","phase":"ready"}""")]
    [InlineData("""{"mode":true,"phase":"ready"}""")]
    public async Task RejectsInvalidStatusPayload(string payload) =>
        await Error(ReplyWith(1, payload).GetStatusAsync(TestToken), CoreError.InvalidResponse);

    [Fact]
    public async Task RejectsUncorrelatedResponses()
    {
        var client = ReplyWith(1, """{"mode":"mock","phase":"ready"}""", false);
        await Error(client.GetStatusAsync(TestToken), CoreError.InvalidResponse);
    }

    [Fact]
    public async Task RejectsNullMonitorEntries()
    {
        var client = ReplyWith(1, """{"monitors":[null]}""");
        await Error(client.ListMonitorsAsync(TestToken), CoreError.InvalidResponse);
    }

    [Fact]
    public async Task PropagatesAnExplicitServerError()
    {
        var client = new CoreClient(new StubTransport((bytes, _) => Task.FromResult(
            MakeResponse(bytes, 1, "null", true, "InvalidPayload"))), TimeSpan.FromSeconds(2));
        await Error(client.GetStatusAsync(TestToken), CoreError.InvalidPayload);
    }

    [Fact]
    public async Task ConvertsElapsedDeadlineToTimeout()
    {
        var client = new CoreClient(new StubTransport(NeverReplies), TimeSpan.FromMilliseconds(35));
        await Error(client.GetStatusAsync(TestToken), CoreError.Timeout);
    }

    [Fact]
    public async Task PreservesCallerCancellation()
    {
        var client = new CoreClient(new StubTransport(NeverReplies), TimeSpan.FromSeconds(2));
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(TestToken);
        cancel.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => client.GetStatusAsync(cancel.Token));
    }

    [Fact]
    public async Task FrameUsesByteLengthAndRejectsOversizedPrefix()
    {
        byte[] body = Encoding.UTF8.GetBytes("проверка");
        using var stream = new MemoryStream();
        await FrameCodec.WriteAsync(stream, body, TestToken);
        Assert.Equal(body.Length, stream.ToArray()[0]);
        stream.Position = 0;
        Assert.Equal(body, await FrameCodec.ReadAsync(stream, TestToken));

        using var oversized = new MemoryStream([1, 0, 1, 0]);
        await Error(FrameCodec.ReadAsync(oversized, TestToken), CoreError.InvalidResponse);
    }

    [Fact]
    public async Task TruncatedFrameIsAnIoFailure()
    {
        using var stream = new MemoryStream([2, 0, 0, 0, 1]);
        await Assert.ThrowsAsync<EndOfStreamException>(() => FrameCodec.ReadAsync(stream, TestToken));
    }

    private static CoreClient ReplyWith(int version, string payload, bool correlate = true) =>
        new(new StubTransport((bytes, _) => Task.FromResult(MakeResponse(bytes, version, payload, correlate))),
            TimeSpan.FromSeconds(2));

    private static byte[] MakeResponse(byte[] bytes, int version, string payload, bool correlate, string? error = null)
    {
        using var doc = JsonDocument.Parse(bytes);
        string? id = correlate ? doc.RootElement.GetProperty("requestId").GetString() : "different-id";
        return Encoding.UTF8.GetBytes($$"""{"protocolVersion":{{version}},"requestId":"{{id}}","result":{{payload}},"errorCode":{{JsonSerializer.Serialize(error)}}}""");
    }

    private static async Task<byte[]> NeverReplies(byte[] _, CancellationToken token)
    {
        await Task.Delay(Timeout.InfiniteTimeSpan, token);
        return [];
    }

    private static async Task Error(Task call, CoreError expected)
    {
        var failure = await Assert.ThrowsAsync<CoreProtocolException>(() => call);
        Assert.Equal(expected, failure.Code);
    }

    private sealed class StubTransport(Func<byte[], CancellationToken, Task<byte[]>> exchange) : ICoreTransport
    {
        public Task<byte[]> ExchangeAsync(byte[] bytes, CancellationToken token) => exchange(bytes, token);
    }
}
