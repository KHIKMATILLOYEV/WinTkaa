// SPDX-License-Identifier: GPL-3.0-only
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

internal sealed class CoreProcessTransport : ICoreTransport, IDisposable
{
    private readonly object sync = new();
    private Session? session;
    private bool disposed;

    public async Task<byte[]> ExchangeAsync(byte[] request, CancellationToken token)
    {
        Session current;
        lock (sync)
        {
            token.ThrowIfCancellationRequested();
            ObjectDisposedException.ThrowIf(disposed, this);
            current = session ??= StartSession();
        }

        try
        {
            if (!current.Pipe.IsConnected)
                await current.Pipe.ConnectAsync(token).ConfigureAwait(false);

            await FrameCodec.WriteAsync(current.Pipe, request, token).ConfigureAwait(false);
            return await FrameCodec.ReadAsync(current.Pipe, token).ConfigureAwait(false);
        }
        catch
        {
            lock (sync)
            {
                if (ReferenceEquals(session, current))
                    CloseSession();
            }
            token.ThrowIfCancellationRequested();
            throw;
        }
    }

    public void Dispose()
    {
        lock (sync)
        {
            disposed = true;
            CloseSession();
        }
    }

    private void CloseSession()
    {
        session?.Dispose();
        session = null;
    }

    private static Session StartSession()
    {
        string id = Guid.NewGuid().ToString("N");
        var pipe = new NamedPipeClientStream(".", $"WinTkaa.M03.{id}", PipeDirection.InOut,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        var start = new ProcessStartInfo
        {
            FileName = Path.Combine(AppContext.BaseDirectory, "WinTkaa.Core.exe"),
            UseShellExecute = false,
            RedirectStandardError = true,
            CreateNoWindow = true
        };
        start.ArgumentList.Add("--mock-pipe");
        start.ArgumentList.Add(id);
        var process = new Process { StartInfo = start };
        process.ErrorDataReceived += (_, line) =>
        {
            if (line.Data is not null)
                Trace.WriteLine(line.Data);
        };
        try
        {
            if (!process.Start())
                throw new IOException("Core startup did not create a process.");
            process.BeginErrorReadLine();
            return new Session(pipe, process);
        }
        catch (Exception e) when (e is Win32Exception or InvalidOperationException or IOException)
        {
            pipe.Dispose();
            process.Dispose();
            throw new IOException("Unable to start the bundled Core.", e);
        }
    }

    private sealed record Session(NamedPipeClientStream Pipe, Process Process) : IDisposable
    {
        public void Dispose()
        {
            // EOF ends the child server. Unconnected servers have a bounded startup wait.
            Pipe.Dispose();
            Process.Dispose();
        }
    }
}
