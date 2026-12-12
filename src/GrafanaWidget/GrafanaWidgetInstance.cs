using System.Net.Http;
using GrafanaWidget.Core;
using Microsoft.Windows.Widgets.Providers;
using CoreWidgetSize = GrafanaWidget.Core.WidgetSize;
using HostWidgetSize = Microsoft.Windows.Widgets.WidgetSize;

namespace GrafanaWidget;

/// <summary>
/// State and behaviour of a single pinned Grafana panel widget.
/// </summary>
internal sealed class GrafanaWidgetInstance : IDisposable
{
    private readonly object _gate = new();
    private readonly GrafanaClient _client;

    private WidgetSettings _settings;
    private CoreWidgetSize _size;
    private bool _isActive;
    private bool _inCustomization;
    private bool _disposed;
    private Timer? _timer;
    private CancellationTokenSource? _refreshCts;
    private DateTimeOffset _lastRefresh = DateTimeOffset.MinValue;

    public GrafanaWidgetInstance(WidgetContext context, string? customState, GrafanaClient client)
    {
        Id = context.Id;
        _client = client;
        _settings = WidgetSettings.FromJson(customState);
        _size = MapSize(context.Size);
    }

    public string Id { get; }

    public void Show()
    {
        if (_settings.IsConfigured)
        {
            _ = RefreshAsync();
        }
        else
        {
            ShowConfiguration(_settings);
        }
    }

    public void Activate()
    {
        lock (_gate)
        {
            _isActive = true;
            RestartTimer();
        }

        var stale = DateTimeOffset.Now - _lastRefresh > TimeSpan.FromMinutes(_settings.RefreshMinutes);
        if (!_inCustomization && (stale || !_settings.IsConfigured))
        {
            Show();
        }
    }

    public void Deactivate()
    {
        lock (_gate)
        {
            _isActive = false;
            RestartTimer();
        }
    }

    public void OnContextChanged(WidgetContext context)
    {
        var newSize = MapSize(context.Size);
        if (newSize == _size)
        {
            return;
        }

        _size = newSize;
        if (!_inCustomization && _settings.IsConfigured)
        {
            _ = RefreshAsync();
        }
    }

    public void BeginCustomization()
    {
        _inCustomization = true;
        CancelRefresh();
        ShowConfiguration(_settings);
    }

    public void OnAction(string verb, string data)
    {
        switch (verb)
        {
            case "refresh":
                _ = RefreshAsync();
                break;
            case "configure":
                BeginCustomization();
                break;
            case "save":
                Save(data);
                break;
            case "cancel":
                _inCustomization = false;
                Show();
                break;
        }
    }

    public void Dispose()
    {
        lock (_gate)
        {
            _disposed = true;
            _timer?.Dispose();
            _timer = null;
        }

        CancelRefresh();
    }

    private void Save(string data)
    {
        if (!WidgetSettings.TryParseInputs(data, out var parsed, out var token, out var errors))
        {
            ShowConfiguration(parsed, errors);
            return;
        }

        if (token.Length > 0)
        {
            TokenStore.Set(Id, token);
        }

        _settings = parsed;
        _inCustomization = false;
        lock (_gate)
        {
            RestartTimer();
        }

        ShowMessage("Loading…", "Fetching panel from Grafana.");
        _ = RefreshAsync();
    }

    private async Task RefreshAsync()
    {
        var settings = _settings;
        if (!settings.IsConfigured)
        {
            ShowConfiguration(settings);
            return;
        }

        var cts = new CancellationTokenSource();
        Interlocked.Exchange(ref _refreshCts, cts)?.Cancel();
        var ct = cts.Token;
        var token = TokenStore.Get(Id) ?? "";
        var (width, height) = WidgetCardData.GetRenderSize(_size);

        try
        {
            if (string.IsNullOrWhiteSpace(settings.Title))
            {
                var title = await TryGetTitleAsync(settings, token, ct).ConfigureAwait(false);
                if (!string.IsNullOrWhiteSpace(title))
                {
                    settings = settings with { Title = title };
                    // Cache the title unless the user re-configured the widget while we were fetching.
                    var current = _settings;
                    if (current.GrafanaUrl == settings.GrafanaUrl && current.DashboardUid == settings.DashboardUid &&
                        current.PanelId == settings.PanelId)
                    {
                        _settings = current with { Title = title };
                    }
                }
            }

            var png = await _client.RenderPanelAsync(settings, token, width, height, ct).ConfigureAwait(false);
            ct.ThrowIfCancellationRequested();
            if (_inCustomization)
            {
                return;
            }

            _lastRefresh = DateTimeOffset.Now;
            Push(Templates.Panel, WidgetCardData.ForPanel(settings, png, settings.Title, _lastRefresh));
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
        }
        catch (Exception ex) when (!_inCustomization)
        {
            ShowMessage("Couldn't load panel", Describe(ex), settings);
        }
    }

    private async Task<string?> TryGetTitleAsync(WidgetSettings settings, string token, CancellationToken ct)
    {
        try
        {
            return await _client.GetPanelTitleAsync(settings, token, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is GrafanaException or HttpRequestException or System.Text.Json.JsonException)
        {
            return null;
        }
    }

    private static string Describe(Exception ex) => ex switch
    {
        GrafanaException => ex.Message,
        HttpRequestException => $"Couldn't reach Grafana: {ex.Message}",
        TaskCanceledException => "Grafana took too long to respond.",
        _ => ex.Message,
    };

    private void ShowConfiguration(WidgetSettings settings, IReadOnlyList<string>? errors = null) =>
        Push(Templates.Configure, WidgetCardData.ForConfiguration(settings, TokenStore.Get(Id) is not null, errors));

    private void ShowMessage(string title, string message, WidgetSettings? settings = null) =>
        Push(Templates.Message, WidgetCardData.ForMessage(title, message, settings));

    private void Push(string template, string data)
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            WidgetManager.GetDefault().UpdateWidget(new WidgetUpdateRequestOptions(Id)
            {
                Template = template,
                Data = data,
                CustomState = _settings.ToJson(),
            });
        }
        catch (Exception)
        {
            // The widget may have been removed by the host in the meantime.
        }
    }

    private void CancelRefresh() => Interlocked.Exchange(ref _refreshCts, null)?.Cancel();

    // Caller must hold _gate.
    private void RestartTimer()
    {
        _timer?.Dispose();
        _timer = null;
        if (_disposed || !_isActive || !_settings.IsConfigured)
        {
            return;
        }

        var interval = TimeSpan.FromMinutes(Math.Max(WidgetSettings.MinRefreshMinutes, _settings.RefreshMinutes));
        _timer = new Timer(_ =>
        {
            if (!_inCustomization)
            {
                _ = RefreshAsync();
            }
        }, null, interval, interval);
    }

    private static CoreWidgetSize MapSize(HostWidgetSize size) => size switch
    {
        HostWidgetSize.Small => CoreWidgetSize.Small,
        HostWidgetSize.Large => CoreWidgetSize.Large,
        _ => CoreWidgetSize.Medium,
    };
}
