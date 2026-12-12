using System.Text.Json.Nodes;

namespace GrafanaWidget.Core;

public enum WidgetSize
{
    Small,
    Medium,
    Large,
}

/// <summary>
/// Builds the JSON data payloads bound to the Adaptive Card templates.
/// </summary>
public static class WidgetCardData
{
    public static (int Width, int Height) GetRenderSize(WidgetSize size) => size switch
    {
        WidgetSize.Small => (300, 180),
        WidgetSize.Medium => (600, 240),
        _ => (600, 520),
    };

    public static string ForPanel(
        WidgetSettings settings, byte[] png, string title, DateTimeOffset updated)
    {
        var data = new JsonObject
        {
            ["title"] = string.IsNullOrWhiteSpace(title) ? "Grafana panel" : title,
            ["imageData"] = $"data:image/png;base64,{Convert.ToBase64String(png)}",
            ["dashboardUrl"] = GrafanaClient.BuildDashboardUri(settings).ToString(),
            ["updated"] = updated.ToLocalTime().ToString("t"),
        };
        return data.ToJsonString();
    }

    public static string ForMessage(string title, string message, WidgetSettings? settings = null)
    {
        var data = new JsonObject
        {
            ["title"] = title,
            ["message"] = message,
            ["dashboardUrl"] = settings is { IsConfigured: true }
                ? GrafanaClient.BuildDashboardUri(settings).ToString()
                : "",
        };
        return data.ToJsonString();
    }

    public static string ForConfiguration(WidgetSettings settings, bool hasToken, IReadOnlyList<string>? errors = null)
    {
        var data = new JsonObject
        {
            ["grafanaUrl"] = settings.GrafanaUrl,
            ["dashboardUid"] = settings.DashboardUid,
            ["panelId"] = settings.PanelId > 0 ? settings.PanelId.ToString() : "",
            ["orgId"] = settings.OrgId.ToString(),
            ["from"] = settings.From,
            ["refreshMinutes"] = settings.RefreshMinutes.ToString(),
            ["theme"] = settings.Theme,
            ["tokenHint"] = hasToken
                ? "A token is saved. Leave blank to keep it."
                : "Grafana service account token (Viewer role is enough).",
            ["hasErrors"] = errors is { Count: > 0 },
            ["errors"] = errors is { Count: > 0 } ? string.Join("\n", errors) : "",
        };
        return data.ToJsonString();
    }

    public static WidgetSize ParseSize(string? size) => size?.ToLowerInvariant() switch
    {
        "small" => WidgetSize.Small,
        "large" => WidgetSize.Large,
        _ => WidgetSize.Medium,
    };
}
