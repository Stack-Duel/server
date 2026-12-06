using Azure.Identity;

namespace StackDuel.Api.Configuration;

public static class KeyVaultConfiguration
{
    private const string UriKey = "KeyVault:Uri";

    public static void AddKeyVaultIfConfigured(this IConfigurationBuilder configuration)
    {
        string? uri = configuration.Build()[UriKey];

        if (string.IsNullOrWhiteSpace(uri) || !Uri.TryCreate(uri, UriKind.Absolute, out Uri? vaultUri))
            return;

        configuration.AddAzureKeyVault(vaultUri, new DefaultAzureCredential());
    }
}