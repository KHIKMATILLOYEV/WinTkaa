// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Windows;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

public partial class App : Application
{
    private readonly CancellationTokenSource lifetime = new();
    private CoreProcessTransport? transport;

    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        bool smoke = args.Args is ["--smoke-test"];
        if (smoke)
            Trace.Listeners.Add(new ConsoleTraceListener(useErrorStream: true));

        transport = new CoreProcessTransport();
        var client = new CoreClient(transport, TimeSpan.FromSeconds(8));
        var viewModel = new StudioViewModel(client, lifetime.Token);
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;

        if (smoke)
        {
            await viewModel.RefreshAsync();
            bool initialized = Environment.Is64BitProcess && window.IsInitialized &&
                window.Content is FrameworkElement && window.Title == "WinTkaa Studio";
            Shutdown(initialized && viewModel.Connected && viewModel.Monitors.Length == 2 ? 0 : 1);
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
        await viewModel.RefreshCommand.ExecuteAsync(null);
    }

    protected override void OnExit(ExitEventArgs args)
    {
        lifetime.Cancel();
        transport?.Dispose();
        lifetime.Dispose();
        base.OnExit(args);
    }
}
