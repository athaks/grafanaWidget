# grafanaWidget
Grafana Widget for Windows 11 Widgets Board

A C# (WPF + WebView2) widget that shows a Grafana dashboard in a small always-on-top window.

Set the dashboard URL in `GrafanaWidget/settings.json` (`grafanaUrl`) or pass it as the first argument.
Build/run on Windows 11: `dotnet run --project GrafanaWidget` (requires the WebView2 runtime).
