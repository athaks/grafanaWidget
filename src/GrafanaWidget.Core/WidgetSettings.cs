using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrafanaWidget.Core;

/// <summary>
/// Per-widget configuration. Persisted as the widget's CustomState.
/// The API token is intentionally not part of this record; it is stored separately in a secure store.
/// </summary>
public sealed record WidgetSettings
{
    public const int MinRefreshMinutes = 1;
    public const int MaxRefreshMinutes = 1440;

    public static readonly IReadOnlyList<string> AllowedThemes = ["dark", "light"];

    public string GrafanaUrl { get; init; } = "";
    public string DashboardUid { get; init; } = "";
    public int PanelId { get; init; }
    public int OrgId { get; init; } = 1;
    public string From { get; init; } = "now-6h";
    public string To { get; init; } = "now";
    public int RefreshMinutes { get; init; } = 5;
    public string Theme { get; init; } = "dark";
    public string Title { get; init; } = "";

    [JsonIgnore]
    public bool IsConfigured =>
        Uri.TryCreate(GrafanaUrl, UriKind.Absolute, out _) &&
        !string.IsNullOrWhiteSpace(DashboardUid) &&
        PanelId > 0;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    public string ToJson() => JsonSerializer.Serialize(this, JsonOptions);

    public static WidgetSettings FromJson(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new WidgetSettings();
        }

        try
        {
            return JsonSerializer.Deserialize<WidgetSettings>(json, JsonOptions) ?? new WidgetSettings();
        }
        catch (JsonException)
        {
            return new WidgetSettings();
        }
    }

    /// <summary>
    /// Parses the inputs submitted from the configuration Adaptive Card.
    /// </summary>
    /// <param name="inputsJson">The Action.Execute data payload (JSON object of input id to value).</param>
    /// <param name="settings">The parsed settings when valid.</param>
    /// <param name="apiToken">The submitted token; empty means "keep the existing token".</param>
    /// <param name="errors">Validation errors, empty when valid.</param>
    public static bool TryParseInputs(
        string? inputsJson,
        out WidgetSettings settings,
        out string apiToken,
        out IReadOnlyList<string> errors)
    {
        var values = ReadInputs(inputsJson);
        string Get(string key) => values.TryGetValue(key, out var v) ? v.Trim() : "";

        var errorList = new List<string>();

        var url = Get("grafanaUrl").TrimEnd('/');
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            errorList.Add("Grafana URL must be an absolute http(s) URL.");
        }

        var dashboardUid = Get("dashboardUid");
        if (dashboardUid.Length == 0)
        {
            errorList.Add("Dashboard UID is required.");
        }

        if (!int.TryParse(Get("panelId"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var panelId) || panelId <= 0)
        {
            errorList.Add("Panel ID must be a positive number.");
        }

        var orgIdText = Get("orgId");
        var orgId = 1;
        if (orgIdText.Length > 0 &&
            (!int.TryParse(orgIdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out orgId) || orgId <= 0))
        {
            errorList.Add("Org ID must be a positive number.");
        }

        var refreshText = Get("refreshMinutes");
        var refresh = 5;
        if (refreshText.Length > 0 &&
            (!int.TryParse(refreshText, NumberStyles.Integer, CultureInfo.InvariantCulture, out refresh) ||
             refresh < MinRefreshMinutes || refresh > MaxRefreshMinutes))
        {
            errorList.Add($"Refresh interval must be between {MinRefreshMinutes} and {MaxRefreshMinutes} minutes.");
        }

        var from = Get("from");
        var theme = Get("theme").ToLowerInvariant();

        settings = new WidgetSettings
        {
            GrafanaUrl = url,
            DashboardUid = dashboardUid,
            PanelId = panelId,
            OrgId = orgId,
            From = from.Length > 0 ? from : "now-6h",
            To = "now",
            RefreshMinutes = refresh,
            Theme = AllowedThemes.Contains(theme) ? theme : "dark",
        };
        apiToken = Get("apiToken");
        errors = errorList;
        return errorList.Count == 0;
    }

    private static Dictionary<string, string> ReadInputs(string? json)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        if (string.IsNullOrWhiteSpace(json))
        {
            return result;
        }

        try
        {
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return result;
            }

            foreach (var prop in doc.RootElement.EnumerateObject())
            {
                result[prop.Name] = prop.Value.ValueKind switch
                {
                    JsonValueKind.String => prop.Value.GetString() ?? "",
                    JsonValueKind.Number => prop.Value.GetRawText(),
                    _ => "",
                };
            }
        }
        catch (JsonException)
        {
        }

        return result;
    }
}
