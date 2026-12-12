using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using GrafanaWidget.Core;
using Microsoft.Windows.Widgets.Providers;

namespace GrafanaWidget;

[ComVisible(true)]
[ComDefaultInterface(typeof(IWidgetProvider))]
[Guid(ClsidString)]
public sealed class WidgetProvider : IWidgetProvider, IWidgetProvider2
{
    // Must match the CLSID in Package.appxmanifest.
    public const string ClsidString = "0B62651B-078A-4399-83AE-EAA1FDB4B94E";
    public const string PanelDefinitionId = "Grafana_Panel";

    public static readonly Guid Clsid = new(ClsidString);

    /// <summary>Signalled when the last widget is removed so the COM server process can exit.</summary>
    public static ManualResetEvent ExitEvent { get; } = new(false);

    private static readonly ConcurrentDictionary<string, GrafanaWidgetInstance> Widgets = new();
    private static readonly GrafanaClient Client = new(new HttpClient { Timeout = TimeSpan.FromSeconds(60) });

    public WidgetProvider()
    {
        RecoverRunningWidgets();
    }

    public void CreateWidget(WidgetContext widgetContext)
    {
        var widget = GetOrAdd(widgetContext, customState: null);
        widget.OnContextChanged(widgetContext);
        widget.Show();
    }

    public void DeleteWidget(string widgetId, string customState)
    {
        if (Widgets.TryRemove(widgetId, out var widget))
        {
            widget.Dispose();
        }

        TokenStore.Remove(widgetId);

        if (Widgets.IsEmpty)
        {
            ExitEvent.Set();
        }
    }

    public void OnActionInvoked(WidgetActionInvokedArgs actionInvokedArgs) =>
        Find(actionInvokedArgs.WidgetContext.Id)?.OnAction(actionInvokedArgs.Verb, actionInvokedArgs.Data);

    public void OnWidgetContextChanged(WidgetContextChangedArgs contextChangedArgs) =>
        Find(contextChangedArgs.WidgetContext.Id)?.OnContextChanged(contextChangedArgs.WidgetContext);

    public void Activate(WidgetContext widgetContext) => GetOrAdd(widgetContext, customState: null).Activate();

    public void Deactivate(string widgetId) => Find(widgetId)?.Deactivate();

    public void OnCustomizationRequested(WidgetCustomizationRequestedArgs customizationInvokedArgs) =>
        Find(customizationInvokedArgs.WidgetContext.Id)?.BeginCustomization();

    private static GrafanaWidgetInstance? Find(string widgetId) =>
        Widgets.TryGetValue(widgetId, out var widget) ? widget : null;

    private static GrafanaWidgetInstance GetOrAdd(WidgetContext context, string? customState) =>
        Widgets.GetOrAdd(context.Id, _ => new GrafanaWidgetInstance(context, customState, Client));

    /// <summary>
    /// The provider process may be restarted while widgets are pinned; restore their state from the host.
    /// </summary>
    private static void RecoverRunningWidgets()
    {
        WidgetInfo[] infos;
        try
        {
            infos = WidgetManager.GetDefault().GetWidgetInfos();
        }
        catch (Exception)
        {
            return;
        }

        foreach (var info in infos ?? [])
        {
            var context = info.WidgetContext;
            if (context.DefinitionId == PanelDefinitionId)
            {
                GetOrAdd(context, info.CustomState);
            }
        }
    }
}
