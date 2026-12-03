// SPDX-License-Identifier: GPL-3.0-only
using System.Diagnostics;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using WinTkaa.Contracts;

namespace WinTkaa.Studio;

internal sealed class StudioViewModel : ObservableObject
{
    private readonly CoreClient client;
    private readonly CancellationToken lifetime;
    private string status = "Ожидание Core";
    private string capabilities = "";
    private string[] monitors = [];

    public StudioViewModel(CoreClient client, CancellationToken lifetime)
    {
        this.client = client;
        this.lifetime = lifetime;
        RefreshCommand = new AsyncRelayCommand(() => RefreshAsync());
    }

    public IAsyncRelayCommand RefreshCommand { get; }
    public string Status { get => status; private set => SetProperty(ref status, value); }
    public string Capabilities { get => capabilities; private set => SetProperty(ref capabilities, value); }
    public string[] Monitors { get => monitors; private set => SetProperty(ref monitors, value); }
    public bool Connected { get; private set; }

    public async Task RefreshAsync()
    {
        Connected = false;
        Status = "Подключение к Core…";
        Capabilities = "";
        Monitors = [];
        try
        {
            var core = await client.GetStatusAsync(lifetime);
            if (core.Mode != "mock" || core.Phase != "ready")
                throw new CoreProtocolException(CoreError.InvalidResponse);

            var registry = await client.GetCapabilitiesAsync(lifetime);
            var snapshot = await client.ListMonitorsAsync(lifetime);
            int available = registry.Capabilities.Count(capability => capability.Availability == "mock");
            Monitors = snapshot.Monitors.Select(monitor =>
                $"{monitor.Label} · {monitor.Width} × {monitor.Height}").ToArray();
            Capabilities = $"Доступно в демонстрации: {available} из {registry.Capabilities.Length} операций";
            Connected = true;
            Status = "Core подключён · симуляция";
            WriteEvent("connection_ready");
        }
        catch (CoreProtocolException e)
        {
            Status = e.Code switch
            {
                CoreError.Timeout => "Core не ответил вовремя. Повтори подключение.",
                CoreError.TransportUnavailable => "Не удалось запустить Core или подключиться к нему.",
                _ => $"Ошибка протокола Core ({e.Code})"
            };
            WriteEvent("connection_failed", e.Code.ToString(), e.InnerException?.GetType().Name);
        }
        catch (OperationCanceledException) when (lifetime.IsCancellationRequested)
        {
            WriteEvent("connection_cancelled");
        }
    }

    private static void WriteEvent(string name, string? errorCode = null, string? cause = null) =>
        Trace.WriteLine(JsonSerializer.Serialize(new { component = "studio", @event = name, errorCode, cause }));
}
