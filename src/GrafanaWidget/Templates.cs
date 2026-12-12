using System.Reflection;

namespace GrafanaWidget;

internal static class Templates
{
    public static readonly string Panel = Load("Panel.json");
    public static readonly string Message = Load("Message.json");
    public static readonly string Configure = Load("Configure.json");

    private static string Load(string name)
    {
        using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream($"Templates.{name}")
            ?? throw new InvalidOperationException($"Missing embedded template {name}.");
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }
}
