# grafanaWidget
Grafana Widget for Windows 11 Widgets Board

Pin any Grafana dashboard panel to the Windows 11 Widgets Board. Each widget renders a panel as an image
(via Grafana's image renderer), refreshes it on an interval, and opens the panel in Grafana when clicked.

## Features

- Small, medium and large widget sizes; multiple widgets (e.g. one per panel)
- Per-widget settings: Grafana URL, API token, dashboard UID, panel ID, org ID, time range, theme, refresh interval
- API tokens are stored in the Windows Credential Locker, never in widget state
- Panel titles are fetched automatically (including panels inside collapsed rows)

## Requirements

- Windows 11 with the Widgets Board
- [.NET 10 SDK](https://dotnet.microsoft.com/download) and Visual Studio 2022+ with the Windows App SDK / MSIX tooling
- A Grafana instance with the [Grafana Image Renderer](https://grafana.com/grafana/plugins/grafana-image-renderer/)
  plugin or service, and a [service account token](https://grafana.com/docs/grafana/latest/administration/service-accounts/)
  with at least the *Viewer* role (or anonymous access)

## Project layout

| Path | Purpose |
| --- | --- |
| `src/GrafanaWidget` | Packaged (MSIX) Windows App SDK widget provider: out-of-proc COM server implementing `IWidgetProvider` |
| `src/GrafanaWidget/Templates` | Adaptive Card templates (panel, message, settings) |
| `src/GrafanaWidget.Core` | Platform-independent Grafana client, settings parsing and card data |
| `tests/GrafanaWidget.Core.Tests` | xUnit tests for the core library |

## Build and run

1. Open `GrafanaWidget.slnx` in Visual Studio, select the `x64` (or `ARM64`) platform, and deploy the
   `GrafanaWidget` project (*Build > Deploy Solution*).
2. Open the Widgets Board (<kbd>Win</kbd>+<kbd>W</kbd>), choose **+ Add widgets**, and pin **Grafana panel**.
3. Fill in the settings card and press **Save**. Use the widget's **⋯ > Customize** menu to change them later.

Finding the IDs: the dashboard UID is in the dashboard URL (`/d/<uid>/<slug>`); the panel ID is the `viewPanel`
(or `editPanel`) query parameter when you view or edit a panel.

Run the tests (works on any OS):

```bash
dotnet test tests/GrafanaWidget.Core.Tests
```

## How it works

The Widgets host activates `GrafanaWidget.exe` through the COM CLSID declared in `Package.appxmanifest`
(it must match `WidgetProvider.ClsidString`). While a widget is active, the provider periodically requests
`/render/d-solo/<uid>/_?panelId=…` at a size matching the widget, and pushes the PNG into the Adaptive Card
as a `data:` URI.

## Troubleshooting

- **"Grafana did not return an image"**: the image renderer is not installed, or the request was redirected to a login page.
- **"Grafana rejected the API token"**: the token is invalid or lacks access to the dashboard's folder or org.
- To debug the provider, attach Visual Studio to `GrafanaWidget.exe` after adding the widget.
