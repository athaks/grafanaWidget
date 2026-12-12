using System.Net;
using System.Text;
using System.Text.Json;
using GrafanaWidget.Core;

namespace GrafanaWidget.Core.Tests;

public class GrafanaClientTests
{
    private static readonly WidgetSettings Settings = new()
    {
        GrafanaUrl = "https://grafana.example.com/sub/",
        DashboardUid = "abc 123",
        PanelId = 4,
        OrgId = 2,
        From = "now-1h",
        Theme = "light",
    };

    [Fact]
    public void BuildRenderUri_PreservesSubPathAndEscapesValues()
    {
        var uri = GrafanaClient.BuildRenderUri(Settings, 600, 240);

        Assert.Equal(
            "https://grafana.example.com/sub/render/d-solo/abc%20123/_?orgId=2&panelId=4&from=now-1h&to=now&width=600&height=240&theme=light",
            uri.AbsoluteUri);
    }

    [Fact]
    public void BuildDashboardUri_TargetsPanelView()
    {
        var uri = GrafanaClient.BuildDashboardUri(Settings);

        Assert.Equal(
            "https://grafana.example.com/sub/d/abc%20123/_?orgId=2&viewPanel=4&from=now-1h&to=now",
            uri.AbsoluteUri);
    }

    [Fact]
    public void FindPanelTitle_SearchesCollapsedRowsAndFallsBackToDashboardTitle()
    {
        using var doc = JsonDocument.Parse("""
            {"dashboard":{"title":"Dash","panels":[
              {"id":1,"title":"Top"},
              {"id":2,"type":"row","collapsed":true,"panels":[{"id":7,"title":"Nested"}]}
            ]}}
            """);

        Assert.Equal("Nested", GrafanaClient.FindPanelTitle(doc.RootElement, 7));
        Assert.Equal("Dash", GrafanaClient.FindPanelTitle(doc.RootElement, 99));
    }

    [Fact]
    public async Task RenderPanelAsync_SendsBearerTokenAndReturnsImage()
    {
        HttpRequestMessage? captured = null;
        var client = new GrafanaClient(new HttpClient(new StubHandler(req =>
        {
            captured = req;
            var content = new ByteArrayContent([1, 2, 3]);
            content.Headers.ContentType = new("image/png");
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = content };
        })));

        var bytes = await client.RenderPanelAsync(Settings, "secret", 300, 180);

        Assert.Equal([1, 2, 3], bytes);
        Assert.Equal("Bearer", captured!.Headers.Authorization!.Scheme);
        Assert.Equal("secret", captured.Headers.Authorization.Parameter);
    }

    [Fact]
    public async Task RenderPanelAsync_NonImageResponse_Throws()
    {
        var client = new GrafanaClient(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("<html>login</html>", Encoding.UTF8, "text/html"),
            })));

        var ex = await Assert.ThrowsAsync<GrafanaException>(() => client.RenderPanelAsync(Settings, "", 300, 180));
        Assert.Contains("Image Renderer", ex.Message);
    }

    [Fact]
    public async Task RenderPanelAsync_Unauthorized_ThrowsWithStatus()
    {
        var client = new GrafanaClient(new HttpClient(new StubHandler(_ =>
            new HttpResponseMessage(HttpStatusCode.Unauthorized))));

        var ex = await Assert.ThrowsAsync<GrafanaException>(() => client.RenderPanelAsync(Settings, "bad", 300, 180));
        Assert.Equal(HttpStatusCode.Unauthorized, ex.StatusCode);
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(respond(request));
    }
}
