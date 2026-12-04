// SPDX-License-Identifier: GPL-3.0-only
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

internal sealed class CoreProcessTransport(bool useSimulation) : ICoreTransport, IDisposable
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
            {
                await current.Pipe.ConnectAsync(token).ConfigureAwait(false);
                if (!GetNamedPipeServerProcessId(current.Pipe.SafePipeHandle, out uint serverId) ||
                    serverId != (uint)current.Process.Id)
                    throw new UnauthorizedAccessException("Pipe server does not match the bundled Core process.");
            }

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

    [DllImport("kernel32.dll", ExactSpelling = true, SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetNamedPipeServerProcessId(SafePipeHandle pipe, out uint processId);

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

    private Session StartSession()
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
        start.ArgumentList.Add(useSimulation ? "--mock-pipe" : "--desktop-pipe");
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
            new Session(pipe, process).Dispose();
            throw new IOException("Unable to start the bundled Core.", e);
        }
    }

    private sealed record Session(NamedPipeClientStream Pipe, Process Process) : IDisposable
    {
        public void Dispose()
        {
            Pipe.Dispose();
            try
            {
                // Give the server a chance to exit on EOF. A shell read can be blocked inside Windows.
                if (!Process.WaitForExit(150))
                    Process.Kill();
            }
            catch (InvalidOperationException) { }
            catch (Win32Exception exception) { Trace.WriteLine(exception); }
            finally { Process.Dispose(); }
        }
    }
}
