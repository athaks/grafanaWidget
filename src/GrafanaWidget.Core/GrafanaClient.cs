using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace GrafanaWidget.Core;

public sealed class GrafanaException(string message, HttpStatusCode? statusCode = null) : Exception(message)
{
    public HttpStatusCode? StatusCode { get; } = statusCode;
}

/// <summary>
/// Minimal Grafana HTTP API client. Panel images require the Grafana Image Renderer plugin/service.
/// </summary>
public sealed class GrafanaClient(HttpClient httpClient)
{
    public static Uri BuildRenderUri(WidgetSettings settings, int width, int height)
    {
        var query = new Dictionary<string, string>
        {
            ["orgId"] = settings.OrgId.ToString(CultureInfo.InvariantCulture),
            ["panelId"] = settings.PanelId.ToString(CultureInfo.InvariantCulture),
            ["from"] = settings.From,
            ["to"] = settings.To,
            ["width"] = width.ToString(CultureInfo.InvariantCulture),
            ["height"] = height.ToString(CultureInfo.InvariantCulture),
            ["theme"] = settings.Theme,
        };
        return BuildUri(settings, $"render/d-solo/{Uri.EscapeDataString(settings.DashboardUid)}/_", query);
    }

    public static Uri BuildDashboardUri(WidgetSettings settings)
    {
        var query = new Dictionary<string, string>
        {
            ["orgId"] = settings.OrgId.ToString(CultureInfo.InvariantCulture),
            ["viewPanel"] = settings.PanelId.ToString(CultureInfo.InvariantCulture),
            ["from"] = settings.From,
            ["to"] = settings.To,
        };
        return BuildUri(settings, $"d/{Uri.EscapeDataString(settings.DashboardUid)}/_", query);
    }

    public async Task<byte[]> RenderPanelAsync(
        WidgetSettings settings, string apiToken, int width, int height, CancellationToken cancellationToken = default)
    {
        using var request = CreateRequest(BuildRenderUri(settings, width, height), apiToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);

        var mediaType = response.Content.Headers.ContentType?.MediaType;
        if (mediaType is null || !mediaType.StartsWith("image/", StringComparison.OrdinalIgnoreCase))
        {
            throw new GrafanaException(
                "Grafana did not return an image. Is the Grafana Image Renderer installed?", response.StatusCode);
        }

        return await response.Content.ReadAsByteArrayAsync(cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Returns the panel title (falling back to the dashboard title), or null if not found.
    /// </summary>
    public async Task<string?> GetPanelTitleAsync(
        WidgetSettings settings, string apiToken, CancellationToken cancellationToken = default)
    {
        var uri = BuildUri(
            settings,
            $"api/dashboards/uid/{Uri.EscapeDataString(settings.DashboardUid)}",
            new Dictionary<string, string> { ["orgId"] = settings.OrgId.ToString(CultureInfo.InvariantCulture) });
        using var request = CreateRequest(uri, apiToken);
        using var response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken).ConfigureAwait(false);
        return FindPanelTitle(doc.RootElement, settings.PanelId);
    }

    internal static string? FindPanelTitle(JsonElement dashboardResponse, int panelId)
    {
        if (!dashboardResponse.TryGetProperty("dashboard", out var dashboard))
        {
            return null;
        }

        var title = dashboard.TryGetProperty("panels", out var panels) ? FindInPanels(panels, panelId) : null;
        if (!string.IsNullOrWhiteSpace(title))
        {
            return title;
        }

        return dashboard.TryGetProperty("title", out var dashTitle) ? dashTitle.GetString() : null;
    }

    private static string? FindInPanels(JsonElement panels, int panelId)
    {
        if (panels.ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        foreach (var panel in panels.EnumerateArray())
        {
            if (panel.TryGetProperty("id", out var id) && id.ValueKind == JsonValueKind.Number &&
                id.TryGetInt32(out var value) && value == panelId)
            {
                return panel.TryGetProperty("title", out var t) ? t.GetString() : null;
            }

            // Collapsed rows keep their children in a nested "panels" array.
            if (panel.TryGetProperty("panels", out var nested) && FindInPanels(nested, panelId) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    private static Uri BuildUri(WidgetSettings settings, string path, IReadOnlyDictionary<string, string> query)
    {
        var baseUrl = settings.GrafanaUrl.TrimEnd('/') + "/";
        var queryString = string.Join(
            "&", query.Select(kv => $"{Uri.EscapeDataString(kv.Key)}={Uri.EscapeDataString(kv.Value)}"));
        return new Uri(new Uri(baseUrl), $"{path}?{queryString}");
    }

    private static HttpRequestMessage CreateRequest(Uri uri, string apiToken)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, uri);
        if (!string.IsNullOrEmpty(apiToken))
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiToken);
        }

        return request;
    }

    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var response = await httpClient.SendAsync(request, cancellationToken).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return response;
        }

        var status = response.StatusCode;
        response.Dispose();
        throw new GrafanaException(
            status switch
            {
                HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
                    "Grafana rejected the API token. Check the service account token and its permissions.",
                HttpStatusCode.NotFound => "Dashboard or panel not found (or renderer not installed).",
                _ => $"Grafana request failed with HTTP {(int)status}.",
            },
            status);
    }
}
