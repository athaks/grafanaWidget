using GrafanaWidget.Core;

namespace GrafanaWidget.Core.Tests;

public class WidgetSettingsTests
{
    [Fact]
    public void TryParseInputs_ValidInputs_ParsesAndNormalizes()
    {
        var ok = WidgetSettings.TryParseInputs(
            """{"grafanaUrl":" https://g.example.com/ ","apiToken":"tok","dashboardUid":"uid1","panelId":"3","orgId":"","from":"now-24h","refreshMinutes":"10","theme":"LIGHT"}""",
            out var settings, out var token, out var errors);

        Assert.True(ok);
        Assert.Empty(errors);
        Assert.Equal("tok", token);
        Assert.Equal("https://g.example.com", settings.GrafanaUrl);
        Assert.Equal(3, settings.PanelId);
        Assert.Equal(1, settings.OrgId);
        Assert.Equal("now-24h", settings.From);
        Assert.Equal(10, settings.RefreshMinutes);
        Assert.Equal("light", settings.Theme);
        Assert.True(settings.IsConfigured);
    }

    [Theory]
    [InlineData("""{"grafanaUrl":"ftp://x","dashboardUid":"u","panelId":"1"}""", "Grafana URL")]
    [InlineData("""{"grafanaUrl":"https://x","dashboardUid":"","panelId":"1"}""", "Dashboard UID")]
    [InlineData("""{"grafanaUrl":"https://x","dashboardUid":"u","panelId":"0"}""", "Panel ID")]
    [InlineData("""{"grafanaUrl":"https://x","dashboardUid":"u","panelId":"1","refreshMinutes":"0"}""", "Refresh")]
    [InlineData("not json", "Grafana URL")]
    public void TryParseInputs_InvalidInputs_ReportsError(string json, string expectedError)
    {
        var ok = WidgetSettings.TryParseInputs(json, out _, out _, out var errors);

        Assert.False(ok);
        Assert.Contains(errors, e => e.StartsWith(expectedError));
    }

    [Fact]
    public void Json_RoundTripsAndToleratesGarbage()
    {
        var settings = new WidgetSettings { GrafanaUrl = "https://g", DashboardUid = "u", PanelId = 2, Title = "CPU" };

        Assert.Equal(settings, WidgetSettings.FromJson(settings.ToJson()));
        Assert.Equal(new WidgetSettings(), WidgetSettings.FromJson("{broken"));
        Assert.DoesNotContain("token", settings.ToJson(), StringComparison.OrdinalIgnoreCase);
    }
}
