using GrafanaWidget;

WinRT.ComWrappersSupport.InitializeComWrappers();

var cookie = ComServer.Register(WidgetProvider.Clsid, new WidgetProviderFactory<WidgetProvider>());
try
{
    // The Widgets host activates us via COM ("-RegisterProcessAsComServer"); stay alive until it lets go.
    WidgetProvider.ExitEvent.WaitOne();
}
finally
{
    ComServer.Revoke(cookie);
}
