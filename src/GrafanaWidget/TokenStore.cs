using Windows.Security.Credentials;

namespace GrafanaWidget;

/// <summary>
/// Stores Grafana API tokens in the Windows Credential Locker, keyed by widget id.
/// </summary>
internal static class TokenStore
{
    private const string Resource = "GrafanaWidget";

    public static string? Get(string widgetId)
    {
        try
        {
            var credential = new PasswordVault().Retrieve(Resource, widgetId);
            credential.RetrievePassword();
            return credential.Password;
        }
        catch (Exception)
        {
            // Retrieve throws when no credential exists.
            return null;
        }
    }

    public static void Set(string widgetId, string token)
    {
        Remove(widgetId);
        new PasswordVault().Add(new PasswordCredential(Resource, widgetId, token));
    }

    public static void Remove(string widgetId)
    {
        var vault = new PasswordVault();
        try
        {
            vault.Remove(vault.Retrieve(Resource, widgetId));
        }
        catch (Exception)
        {
        }
    }
}
