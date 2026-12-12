using System;
using System.IO;
using System.Text.Json;
using System.Windows;

namespace GrafanaWidget;

public partial class MainWindow : Window
{
    private const string DefaultUrl = "http://localhost:3000";

    public MainWindow()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            await Browser.EnsureCoreWebView2Async();
            Browser.Source = new Uri(LoadUrl());
        };
    }

    // URL comes from the first command line argument, then settings.json, then the default.
    private static string LoadUrl()
    {
        var args = Environment.GetCommandLineArgs();
        if (args.Length > 1 && Uri.IsWellFormedUriString(args[1], UriKind.Absolute)) return args[1];

        var path = Path.Combine(AppContext.BaseDirectory, "settings.json");
        if (File.Exists(path))
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(path));
            if (doc.RootElement.TryGetProperty("grafanaUrl", out var u) &&
                u.GetString() is { } s && Uri.IsWellFormedUriString(s, UriKind.Absolute)) return s;
        }
        return DefaultUrl;
    }
}
