// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

public partial class App : Application
{
    private readonly CancellationTokenSource lifetime = new();
    private CoreProcessTransport? transport;
    private StudioViewModel? activeViewModel;

    protected override async void OnStartup(StartupEventArgs args)
    {
        base.OnStartup(args);
        bool smoke = args.Args is ["--smoke-test"];
        bool desktopSmoke = args.Args is ["--desktop-smoke-test"];
        bool simulation = smoke || args.Args is ["--simulation"];
        if (smoke || desktopSmoke)
            Trace.Listeners.Add(new ConsoleTraceListener(useErrorStream: true));

        transport = new CoreProcessTransport(simulation);
        var client = new CoreClient(transport, TimeSpan.FromSeconds(8));
        var viewModel = new StudioViewModel(client, lifetime.Token, simulation, savePreferences: !smoke && !desktopSmoke);
        activeViewModel = viewModel;
        StudioPalette.Apply(viewModel.Theme);
        viewModel.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(StudioViewModel.Theme))
                StudioPalette.Apply(viewModel.Theme);
        };
        var window = new MainWindow { DataContext = viewModel };
        MainWindow = window;

        if (desktopSmoke)
        {
            try
            {
                await viewModel.RefreshAsync();
                if (!viewModel.Connected || !viewModel.IsLiveDesktop ||
                    !viewModel.Monitors.All(monitor => monitor.Id == "local" ||
                        monitor.Id.StartsWith("win-display:", StringComparison.Ordinal) ||
                        monitor.Id.StartsWith("win-source:", StringComparison.Ordinal)) ||
                    (SystemParameters.PrimaryScreenWidth > 0 && viewModel.Monitors is [{ Id: "local" }]))
                    throw new InvalidOperationException("Studio did not read the Windows desktop over IPC.");
                Trace.WriteLine("WINTKAA_DESKTOP_QA " + viewModel.DesktopQaSummary());
                Trace.WriteLine("PASS Studio Windows desktop IPC snapshot");
                Shutdown(0);
            }
            catch (Exception exception)
            {
                Trace.WriteLine(exception);
                Shutdown(1);
            }
            return;
        }

        if (smoke)
        {
            try
            {
                string? captures = Environment.GetEnvironmentVariable("WINTKAA_STUDIO_CAPTURE_DIR");
                if (!string.IsNullOrWhiteSpace(captures))
                    RenderOptions.ProcessRenderMode = RenderMode.SoftwareOnly;
                await StudioSmoke.RunAsync(window, viewModel, captures);
                Shutdown(0);
            }
            catch (Exception exception)
            {
                Trace.WriteLine(exception);
                Shutdown(1);
            }
            return;
        }

        ShutdownMode = ShutdownMode.OnMainWindowClose;
        window.Show();
        await viewModel.RefreshCommand.ExecuteAsync(null);
    }

    protected override void OnExit(ExitEventArgs args)
    {
        activeViewModel?.FlushPreferences();
        lifetime.Cancel();
        transport?.Dispose();
        lifetime.Dispose();
        base.OnExit(args);
    }
}
