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
- A Grafana server set up as described in [Grafana server requirements](#grafana-server-requirements)

## Grafana server requirements

The widget only talks to Grafana's HTTP API; nothing is installed on the server besides the image renderer.

Reference setup: **Grafana 13.4** installed from the RPM package (`grafana-13.4.0-1.x86_64`). Paths and commands
below assume that layout (`/etc/grafana/grafana.ini`, systemd unit `grafana-server`, default port `3000`).

1. **Grafana 9.1 or newer** (service accounts were introduced in 9.1); 13.4 meets this.
2. **Image rendering service**: run the [Grafana Image Renderer](https://grafana.com/docs/grafana/latest/setup-grafana/image-rendering/)
   as a separate service. The old `grafana-image-renderer` *plugin* is deprecated and no longer updated, so don't
   install it on Grafana 13. On the Grafana host, for example with Docker or Podman:

   ```bash
   docker run -d --name grafana-image-renderer --restart unless-stopped --network host \
     -e AUTH_TOKEN=<random-secret> grafana/grafana-image-renderer:latest
   ```

   Then point Grafana at it in `/etc/grafana/grafana.ini` and restart (`sudo systemctl restart grafana-server`):

   ```ini
   [rendering]
   ; renderer service (listens on port 8081 by default)
   server_url = http://localhost:8081/render
   ; how the renderer reaches Grafana; must match http_port/root_url
   callback_url = http://localhost:3000/
   ; must match the renderer's AUTH_TOKEN
   renderer_token = <random-secret>
   ```

   Verify it works by using the panel's share menu to open a rendered image (direct link to a PNG), or check
   `/var/log/grafana/grafana.log` for rendering errors. The renderer runs headless Chromium, so make sure the host
   has enough memory and CPU for it. Only the latest renderer version is supported, so keep the image updated.
3. **Authentication**, one of:
   - a [service account](https://grafana.com/docs/grafana/latest/administration/service-accounts/) token with
     at least the **Viewer** role in the org, with view access to the dashboard's folder (recommended); or
   - [anonymous access](https://grafana.com/docs/grafana/latest/setup-grafana/configure-security/configure-authentication/#anonymous-authentication)
     enabled for the org containing the dashboard (leave the token empty).

   If Grafana is behind a reverse proxy or SSO gateway, it must pass the `Authorization: Bearer <token>` header
   through and must not redirect API requests to a login page.
4. **Network access**: the server must be reachable from the Windows PC over HTTP or HTTPS at the configured URL
   (with the default RPM install, open port 3000, e.g. `sudo firewall-cmd --permanent --add-port=3000/tcp && sudo firewall-cmd --reload`).
   The renderer port (8081) only needs to be reachable from Grafana, not from the PC.
   For HTTPS, the certificate must be trusted by Windows (self-signed certificates must be added to the
   trusted root store). If Grafana is served from a sub-path, set `root_url`/`serve_from_sub_path` in `grafana.ini`
   and include the sub-path in the widget's Grafana URL.
5. **Endpoints used** (the token needs access to these):
   - `GET /render/d-solo/<dashboard-uid>/_?panelId=…&orgId=…&from=…&to=…&width=…&height=…&theme=…` (panel image)
   - `GET /api/dashboards/uid/<dashboard-uid>` (panel title)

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
