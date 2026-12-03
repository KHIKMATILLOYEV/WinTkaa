// SPDX-License-Identifier: GPL-3.0-only
using System.Buffers.Binary;

namespace WinTkaa.Contracts;

public static class FrameCodec
{
    public const int MaxBodySize = 64 * 1024;

    public static async Task WriteAsync(Stream stream, ReadOnlyMemory<byte> body, CancellationToken token)
    {
        ValidateSize((uint)body.Length);
        var prefix = new byte[4];
        BinaryPrimitives.WriteUInt32LittleEndian(prefix, (uint)body.Length);
        await stream.WriteAsync(prefix, token).ConfigureAwait(false);
        await stream.WriteAsync(body, token).ConfigureAwait(false);
    }

    public static async Task<byte[]> ReadAsync(Stream stream, CancellationToken token)
    {
        var prefix = new byte[4];
        await stream.ReadExactlyAsync(prefix, token).ConfigureAwait(false);
        var length = BinaryPrimitives.ReadUInt32LittleEndian(prefix);
        ValidateSize(length);
        var body = new byte[(int)length];
        await stream.ReadExactlyAsync(body, token).ConfigureAwait(false);
        return body;
    }

    private static void ValidateSize(uint length)
    {
        if (length == 0 || length > MaxBodySize)
            throw new CoreProtocolException(CoreError.InvalidResponse);
    }
}
